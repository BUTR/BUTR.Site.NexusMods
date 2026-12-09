using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.GitHub.Queries.GetGitHubUserInfo;

internal sealed class GetGitHubUserInfoQueryHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.GitHub)] IIntegrationService integrationService,
    IIntegrationHealthService integrationHealthService,
    IGitHubAPIClient gitHubAPIClient)
    : IntegrationUserInfoQueryHandlerBase<GetGitHubUserInfoQuery, GitHubUserInfoModel, GitHubConfiguration>(userService, integrationService, integrationHealthService)
{
    protected override string ProviderName => "GitHub";
    protected override string? GetLinkedUserId(ICurrentUserService s) => s.GitHubUserId;
    protected override JsonTypeInfo<GitHubConfiguration> ConfigTypeInfo => SerializerContext.Default.GitHubConfiguration;
    protected override Task<GitHubUserInfoModel?> FetchUserInfoAsync(GitHubConfiguration configuration, CancellationToken ct) =>
        gitHubAPIClient.GetUserInfoAsync(configuration.AccessToken, ct);
}