using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Commands;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.DependencyInjection;

using NodaTime;
using NodaTime.Extensions;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.AddGitHubToUser;

internal sealed class AddGitHubLinkCommandHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.GitHub)] IIntegrationService integrationService,
    IAccountMergeService accountMergeService,
    IGitHubClient gitHubClient,
    IGitHubAPIClient gitHubAPIClient,
    TimeProvider timeProvider)
    : OAuthLinkCommandHandlerBase<AddGitHubLinkCommand, GitHubConfiguration>(userService, integrationService, accountMergeService)
{
    protected override JsonTypeInfo<GitHubConfiguration> ConfigTypeInfo => SerializerContext.Default.GitHubConfiguration;

    protected override async Task<(IntegrationUserId Id, GitHubConfiguration Config)?> ExchangeAndBuildAsync(AddGitHubLinkCommand command, CancellationToken ct)
    {
        var tokens = await gitHubClient.CreateTokensAsync(command.Code, ct);
        if (tokens is null)
            return null;

        var userInfo = await gitHubAPIClient.GetUserInfoAsync(tokens.AccessToken, ct);
        if (userInfo is null)
            return null;

        var gitHubUserId = IntegrationUserId.From(userInfo.Id.ToString());
        var now = timeProvider.GetCurrentInstant();
        return (gitHubUserId, new GitHubConfiguration
        {
            UserId = gitHubUserId,
            Name = string.IsNullOrEmpty(userInfo.Name) ? userInfo.Login : userInfo.Name,
            Login = userInfo.Login,
            AccessToken = tokens.AccessToken,
            RefreshToken = tokens.RefreshToken,
            AccessTokenExpiresAt = now + Duration.FromSeconds(tokens.ExpiresIn ?? GitHubConfiguration.DefaultAccessTokenLifetimeSeconds),
            RefreshTokenExpiresAt = now + Duration.FromSeconds(tokens.RefreshTokenExpiresIn ?? GitHubConfiguration.DefaultRefreshTokenLifetimeSeconds),
        });
    }
}