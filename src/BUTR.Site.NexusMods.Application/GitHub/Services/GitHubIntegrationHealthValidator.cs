using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

using NodaTime;
using NodaTime.Extensions;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.GitHub.Services;

internal sealed class GitHubIntegrationHealthValidator(
    [FromKeyedServices(IntegrationType.GitHub)] IIntegrationService integrationService,
    IGitHubAPIClient gitHubApiClient,
    IGitHubClient gitHubClient,
    TimeProvider timeProvider)
    : TokenRefreshHealthValidatorBase<GitHubConfiguration>(integrationService)
{
    protected override JsonTypeInfo<GitHubConfiguration> ConfigTypeInfo => SerializerContext.Default.GitHubConfiguration;

    protected override async Task<CredentialStatus?> ProbeAsync(GitHubConfiguration configuration, CancellationToken ct)
    {
        var check = await gitHubApiClient.CheckUserAsync(configuration.AccessToken, ct);
        if (check.IsValid)
            return CredentialStatus.Valid;
        if (check.IsTransient)
            return CredentialStatus.Transient; // provider unreachable; not a credential verdict, no notification
        if (string.IsNullOrWhiteSpace(configuration.RefreshToken))
            return CredentialStatus.Invalid; // definitively rejected (401) and no way to renew

        return null;
    }

    protected override async Task<(GitHubConfiguration?, CredentialStatus)> RefreshAsync(GitHubConfiguration configuration, CancellationToken ct)
    {
        var refresh = await gitHubClient.RefreshTokensAsync(configuration.RefreshToken!, ct);
        if (refresh.Value is not { } tokens)
            return (null, refresh.Status);

        var now = timeProvider.GetCurrentInstant();
        return (configuration.WithRefreshedTokens(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresIn, tokens.RefreshTokenExpiresIn, now), CredentialStatus.Valid);
    }
}