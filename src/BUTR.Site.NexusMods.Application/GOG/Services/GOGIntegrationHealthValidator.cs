using BUTR.Site.NexusMods.Application.GOG.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.GOG.Services;

internal sealed class GOGIntegrationHealthValidator(
    [FromKeyedServices(IntegrationType.GOG)] IIntegrationService integrationService,
    IGOGEmbedClient gogEmbedClient,
    IGOGAuthClient gogAuthClient)
    : TokenRefreshHealthValidatorBase<GOGConfiguration>(integrationService)
{
    protected override JsonTypeInfo<GOGConfiguration> ConfigTypeInfo => SerializerContext.Default.GOGConfiguration;

    protected override async Task<CredentialStatus?> ProbeAsync(GOGConfiguration configuration, CancellationToken ct)
        => await gogEmbedClient.GetUserInfoAsync(configuration.AccessToken, ct) is not null ? CredentialStatus.Valid : null;

    protected override async Task<(GOGConfiguration?, CredentialStatus)> RefreshAsync(GOGConfiguration configuration, CancellationToken ct)
    {
        var check = await gogAuthClient.RefreshTokensAsync(configuration.RefreshToken, ct);
        if (check.Value is not { } tokens)
            return (null, check.Status);

        return (configuration.WithRefreshedTokens(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresAt), CredentialStatus.Valid);
    }
}