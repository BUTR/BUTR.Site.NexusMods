using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Discord.Services;

internal sealed class DiscordIntegrationHealthValidator(
    [FromKeyedServices(IntegrationType.Discord)] IIntegrationService integrationService,
    IDiscordClient discordClient)
    : TokenRefreshHealthValidatorBase<DiscordConfiguration>(integrationService)
{
    protected override JsonTypeInfo<DiscordConfiguration> ConfigTypeInfo => SerializerContext.Default.DiscordConfiguration;

    protected override async Task<CredentialStatus?> ProbeAsync(DiscordConfiguration configuration, CancellationToken ct)
        => await discordClient.GetUserInfoAsync(configuration.AccessToken, ct) is not null ? CredentialStatus.Valid : null;

    protected override async Task<(DiscordConfiguration?, CredentialStatus)> RefreshAsync(DiscordConfiguration configuration, CancellationToken ct)
    {
        var check = await discordClient.RefreshTokensAsync(configuration.RefreshToken ?? string.Empty, ct);
        if (check.Value is not { } tokens)
            return (null, check.Status);

        return (configuration.WithRefreshedTokens(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresAt), CredentialStatus.Valid);
    }
}