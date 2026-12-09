using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.ReconcileMergedPullRequests;

public sealed record ReconcileGitHubMergedPullRequestsCommand : IAppCommand<ReconcileGitHubMergedPullRequestsResult>;

/// <param name="Failures">One line per repository or pull request that could not be reconciled; the others still ran.</param>
public sealed record ReconcileGitHubMergedPullRequestsResult(int Applied, IReadOnlyList<string> Failures);
