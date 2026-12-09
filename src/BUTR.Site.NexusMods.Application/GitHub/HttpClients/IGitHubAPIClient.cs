using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.GitHub.HttpClients;

internal interface IGitHubAPIClient
{
    Task<GitHubUserInfoModel?> GetUserInfoAsync(string accessToken, CancellationToken ct);

    Task<CredentialCheck<GitHubUserInfoModel>> CheckUserAsync(string accessToken, CancellationToken ct);

    Task<GitHubRepositoryModel?> GetRepositoryAsync(string accessToken, GitHubRepositoryId repositoryId, CancellationToken ct);

    Task<GitHubRepositoryModel?> GetRepositoryByIdAsync(string accessToken, long repositoryId, CancellationToken ct);

    Task<IReadOnlyList<GitHubPullRequestModel>> GetRecentlyClosedPullRequestsAsync(string accessToken, GitHubRepositoryId repositoryId, CancellationToken ct);
}