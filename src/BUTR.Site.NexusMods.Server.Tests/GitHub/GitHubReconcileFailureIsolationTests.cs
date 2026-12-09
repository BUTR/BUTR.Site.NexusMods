using BUTR.Site.NexusMods.Application.GitHub.Commands.ReconcileMergedPullRequests;
using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.GitHub.Services;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Logging.Abstractions;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.GitHub;

public sealed class GitHubReconcileFailureIsolationTests
{
    private static readonly Instant Since = Instant.FromUtc(2026, 12, 1, 0, 0);

    private sealed class FakeApiClient : IGitHubAPIClient
    {
        public IReadOnlyList<GitHubPullRequestModel> PullRequests { get; init; } = Array.Empty<GitHubPullRequestModel>();

        public Task<GitHubUserInfoModel?> GetUserInfoAsync(string accessToken, CancellationToken ct) => throw new NotSupportedException();
        public Task<CredentialCheck<GitHubUserInfoModel>> CheckUserAsync(string accessToken, CancellationToken ct) => throw new NotSupportedException();
        public Task<GitHubRepositoryModel?> GetRepositoryAsync(string accessToken, GitHubRepositoryId repositoryId, CancellationToken ct) => throw new NotSupportedException();
        public Task<GitHubRepositoryModel?> GetRepositoryByIdAsync(string accessToken, long repositoryId, CancellationToken ct) =>
            Task.FromResult<GitHubRepositoryModel?>(new GitHubRepositoryModel(repositoryId, "owner/repo", true));
        public Task<IReadOnlyList<GitHubPullRequestModel>> GetRecentlyClosedPullRequestsAsync(string accessToken, GitHubRepositoryId repositoryId, CancellationToken ct) =>
            Task.FromResult(PullRequests);
    }

    private sealed class FakeProcessor : IGitHubMergedPullRequestProcessor
    {
        public List<int> Processed { get; } = new();

        public Task<int> ProcessAsync(long repositoryId, string repositoryFullName, int pullRequestNumber, string title, string? body, Instant mergedAt, CancellationToken ct)
        {
            if (pullRequestNumber == 2)
                throw new InvalidOperationException("The instance of entity type 'AppUserEntity' cannot be tracked");
            Processed.Add(pullRequestNumber);
            return Task.FromResult(1);
        }
    }

    [Fact]
    public async Task ReconcileRepository_FailingPullRequest_DoesNotStopLaterOnes()
    {
        var mergedAt = Since + Duration.FromHours(1);
        var api = new FakeApiClient
        {
            PullRequests = new[]
            {
                new GitHubPullRequestModel(1, "fixes fp:8M4SFHDNM7GXR", null, mergedAt),
                new GitHubPullRequestModel(2, "fixes fp:ABCDEFGH1234K", null, mergedAt),
                new GitHubPullRequestModel(3, "fixes fp:0123456789ABC", null, mergedAt),
            },
        };
        var processor = new FakeProcessor();
        var handler = new ReconcileGitHubMergedPullRequestsCommandHandler(
            null!, null!, api, null!, processor, TimeProvider.System, NullLogger<ReconcileGitHubMergedPullRequestsCommandHandler>.Instance);
        var failures = new List<string>();

        var applied = await handler.ReconcileRepositoryAsync("token", 42, Since, failures, CancellationToken.None);

        Assert.Equal(2, applied);
        Assert.Equal(new[] { 1, 3 }, processor.Processed);
        var failure = Assert.Single(failures);
        Assert.StartsWith("owner/repo#2:", failure, StringComparison.Ordinal);
    }
}
