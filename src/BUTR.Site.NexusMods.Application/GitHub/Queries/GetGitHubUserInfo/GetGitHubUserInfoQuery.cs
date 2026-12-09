using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.GitHub.Queries.GetGitHubUserInfo;

public sealed record GetGitHubUserInfoQuery
    : IAppQuery<GitHubUserInfoModel>;