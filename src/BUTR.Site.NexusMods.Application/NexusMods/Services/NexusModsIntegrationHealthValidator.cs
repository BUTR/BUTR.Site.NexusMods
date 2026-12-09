using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.NexusMods.Services;

internal sealed class NexusModsIntegrationHealthValidator(
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiClient nexusModsApiClient,
    INexusModsUserClient nexusModsUserClient) : IIntegrationHealthValidator
{
    public async Task<CredentialStatus> ValidateAsync(IntegrationEntity integration, CancellationToken ct)
    {
        var configuration = integrationService.DecryptConfiguration(integration, SerializerContext.Default.NexusModsConfiguration);
        if (configuration is null)
            return CredentialStatus.Transient;

        if (configuration.AuthenticationType == NexusModsAuthenticationType.ApiKey)
        {
            if (configuration.APIKey is not { } apiKey || apiKey == NexusModsApiKey.None)
                return CredentialStatus.Transient; // nothing checkable stored
            return (await nexusModsApiClient.ValidateAPIKeyAsync(apiKey, ct)).Status;
        }

        if (configuration.AuthenticationType == NexusModsAuthenticationType.OAuth2)
        {
            if (configuration.AccessToken is not null && await nexusModsUserClient.GetUserInfoAsync(configuration.AccessToken, configuration.RefreshToken, ct) is not null)
                return CredentialStatus.Valid;

            var refresh = await nexusModsUserClient.RefreshTokensAsync(configuration.RefreshToken, ct);
            if (refresh.Value is not { } tokens)
                return refresh.Status;

            await integrationService.UpdateConfigurationAsync(integration.UserId,
                configuration.WithRefreshedTokens(tokens.AccessToken, tokens.RefreshToken),
                SerializerContext.Default.NexusModsConfiguration, ct);
            return CredentialStatus.Valid;
        }

        return CredentialStatus.Transient;
    }
}