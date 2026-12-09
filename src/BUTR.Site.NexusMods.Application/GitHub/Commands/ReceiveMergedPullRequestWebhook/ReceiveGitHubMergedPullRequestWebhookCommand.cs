using BUTR.Site.NexusMods.Application.Commands;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.ReceiveMergedPullRequestWebhook;

public sealed record ReceiveGitHubMergedPullRequestWebhookCommand(
    Guid DeliveryId,
    long RepositoryId,
    string RepositoryFullName,
    int PullRequestNumber,
    string Title,
    string? Body,
    Instant MergedAt) : IAppCommand;