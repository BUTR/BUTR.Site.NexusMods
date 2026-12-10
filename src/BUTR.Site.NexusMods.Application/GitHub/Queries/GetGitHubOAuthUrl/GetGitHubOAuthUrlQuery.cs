using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.GitHub.Queries.GetGitHubOAuthUrl;

public sealed record GetGitHubOAuthUrlQuery
    : IAppQuery<GitHubOAuthUrlModel>;