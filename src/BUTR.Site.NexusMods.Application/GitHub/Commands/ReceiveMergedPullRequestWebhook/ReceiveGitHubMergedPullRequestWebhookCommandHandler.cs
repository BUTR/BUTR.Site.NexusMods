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

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.ReceiveMergedPullRequestWebhook;

internal sealed class ReceiveGitHubMergedPullRequestWebhookCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitHubMergedPullRequestProcessor processor,
    TimeProvider timeProvider) : IAppCommandHandler<ReceiveGitHubMergedPullRequestWebhookCommand>
{
    public async ValueTask<Result> Handle(ReceiveGitHubMergedPullRequestWebhookCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var entity = await unitOfWrite.Query<GitHubWebhookEventEntity>()
            .FirstOrDefaultAsync(x => x.DeliveryId == command.DeliveryId, ct);

        if (entity is { Status: GitHubWebhookEventStatus.Processed })
            return Result.Success();

        if (entity is null)
        {
            entity = GitHubWebhookEventEntity.Create(
                command.DeliveryId, command.RepositoryId, command.RepositoryFullName, command.PullRequestNumber,
                command.Title, command.Body, command.MergedAt, now);
            unitOfWrite.Add(entity);
            await unitOfWrite.SaveChangesAsync(ct); // durable before processing; GitHub does not retry deliveries
        }

        try
        {
            await processor.ProcessAsync(
                command.RepositoryId, command.RepositoryFullName, command.PullRequestNumber,
                command.Title, command.Body, command.MergedAt, ct);
            entity.MarkProcessed(now);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            entity.MarkFailed(e.Message, now);
        }

        await unitOfWrite.SaveChangesAsync(ct);
        return Result.Success();
    }
}