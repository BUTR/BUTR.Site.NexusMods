using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class GitHubWebhookEventEntity : IEntity
{
    public const int MaxAttempts = 5;

    public static GitHubWebhookEventEntity Create(
        Guid deliveryId, long repositoryId, string repositoryFullName, int pullRequestNumber,
        string title, string? body, Instant mergedAt, Instant receivedAt) => new()
        {
            DeliveryId = deliveryId,
            RepositoryId = repositoryId,
            RepositoryFullName = repositoryFullName,
            PullRequestNumber = pullRequestNumber,
            Title = title,
            Body = body,
            MergedAt = mergedAt,
            ReceivedAt = receivedAt,
            Status = GitHubWebhookEventStatus.Pending,
        };

    [IsIdentity]
    public required Guid DeliveryId { get; init; }

    public required long RepositoryId { get; init; }
    public required string RepositoryFullName { get; init; }
    public required int PullRequestNumber { get; init; }
    public required string Title { get; init; }
    public string? Body { get; init; }
    public required Instant MergedAt { get; init; }
    public required Instant ReceivedAt { get; init; }

    public GitHubWebhookEventStatus Status { get; private set; }
    public string? Error { get; private set; }
    public Instant? ProcessedAt { get; private set; }
    public int Attempts { get; private set; }

    public void MarkProcessed(Instant now)
    {
        Status = GitHubWebhookEventStatus.Processed;
        ProcessedAt = now;
        Error = null;
        Attempts++;
    }

    public void MarkFailed(string error, Instant now)
    {
        Status = GitHubWebhookEventStatus.Failed;
        ProcessedAt = now;
        // Truncated so a huge exception payload can't bloat the row.
        Error = error.Length > 2000 ? error[..2000] : error;
        Attempts++;
    }
}