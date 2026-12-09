using BUTR.Site.NexusMods.Application.Commands;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.ProcessMergedPullRequest;

public sealed record ProcessGitHubMergedPullRequestCommand(
    long RepositoryId,
    string RepositoryFullName,
    int PullRequestNumber,
    string Title,
    string? Body,
    Instant MergedAt) : IAppCommand<int>;