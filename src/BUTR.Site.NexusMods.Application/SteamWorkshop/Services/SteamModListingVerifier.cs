using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using System.Linq;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Services;

internal sealed class SteamModListingVerifier(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    ISteamAPIClient steamAPIClient) : IModListingVerifier
{
    public async Task<ModListingVerification> VerifyAsync(ModProviderModId providerModId, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        SteamWorkshopItemInfo? info;
        try
        {
            info = await steamAPIClient.GetWorkshopInfoAsync(SteamWorkshopModId.From(providerModId.Value), ct);
        }
        catch (JsonException)
        {
            // Details Steam answered in an unexpected shape cannot verify the listing.
            return ModListingVerification.NotFound;
        }
        if (info is null)
            return ModListingVerification.NotFound;

        if (TenantUtils.FromTenantToSteamWorkshopAppIds(tenant).All(x => info.AppId != x))
            return ModListingVerification.NotFound;

        var ownedByCaller = userService.SteamUserId is { } steamUserId && info.UserId == steamUserId;
        return new ModListingVerification(true, ownedByCaller, ModNames.FromProvider(info.Name));
    }
}
