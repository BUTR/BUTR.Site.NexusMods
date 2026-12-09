using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.GitHub.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

using System;
using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.SweepWebhookEvents;

internal sealed class SweepGitHubWebhookEventsCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitHubMergedPullRequestProcessor processor,
    TimeProvider timeProvider) : IAppCommandHandler<SweepGitHubWebhookEventsCommand, int>
{
    private const int BatchSize = 500;

    internal static readonly Expression<Func<GitHubWebhookEventEntity, bool>> IsSweepable = x =>
        x.Status != GitHubWebhookEventStatus.Processed && x.Attempts < GitHubWebhookEventEntity.MaxAttempts;

    public async ValueTask<Result<int>> Handle(SweepGitHubWebhookEventsCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var pending = await unitOfWrite.Query<GitHubWebhookEventEntity>()
            .Where(IsSweepable)
            .OrderBy(x => x.Attempts)
            .ThenBy(x => x.ReceivedAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        var processed = 0;
        foreach (var entity in pending)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await processor.ProcessAsync(entity.RepositoryId, entity.RepositoryFullName, entity.PullRequestNumber, entity.Title, entity.Body, entity.MergedAt, ct);
                entity.MarkProcessed(now);
                processed++;
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                entity.MarkFailed(e.Message, now);
            }
        }

        await unitOfWrite.SaveChangesAsync(ct);
        return processed;
    }
}