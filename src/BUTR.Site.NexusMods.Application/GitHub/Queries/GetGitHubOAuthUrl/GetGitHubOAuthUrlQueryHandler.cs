using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.GitHub.Queries.GetGitHubOAuthUrl;

internal sealed class GetGitHubOAuthUrlQueryHandler(
    IGitHubClient gitHubClient) : IAppQueryHandler<GetGitHubOAuthUrlQuery, GitHubOAuthUrlModel?>
{
    public ValueTask<Result<GitHubOAuthUrlModel?>> Handle(GetGitHubOAuthUrlQuery query, CancellationToken ct)
    {
        var (url, state) = gitHubClient.GetOAuthUrl();
        return ValueTask.FromResult<Result<GitHubOAuthUrlModel?>>(new GitHubOAuthUrlModel(url, state));
    }
}