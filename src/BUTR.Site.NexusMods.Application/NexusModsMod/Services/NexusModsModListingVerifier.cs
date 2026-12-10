using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.Extensions.DependencyInjection;

using System.Globalization;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Services;

internal sealed class NexusModsModListingVerifier(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiKeyRevalidator apiKeyRevalidator,
    INexusModsApiClient nexusModsApiClient) : IModListingVerifier
{
    public async Task<ModListingVerification> VerifyAsync(ModProviderModId providerModId, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var gameDomain = tenant.ToGameDomain();

        if (userService.NexusModsUserId is not { } nexusUserId)
            return ModListingVerification.NotFound;

        if (!int.TryParse(providerModId.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var modIdRaw))
            return ModListingVerification.NotFound;

        var (integration, configuration) = await integrationService.GetData(nexusUserId, SerializerContext.Default.NexusModsConfiguration, ct);
        if (integration is null || configuration?.APIKey is not { } apiKey || apiKey == NexusModsApiKey.None)
            return ModListingVerification.NotFound;

        if (await nexusModsApiClient.GetModAsync(gameDomain, NexusModsModId.From(modIdRaw), apiKey, ct) is not { } modInfo)
        {
            await apiKeyRevalidator.CheckAfterFailureAsync(integration.UserId, apiKey, ct);
            return ModListingVerification.NotFound;
        }

        var ownedByCaller = modInfo.User.Id == nexusUserId;
        return new ModListingVerification(true, ownedByCaller, ModNames.FromProvider(modInfo.Name));
    }
}