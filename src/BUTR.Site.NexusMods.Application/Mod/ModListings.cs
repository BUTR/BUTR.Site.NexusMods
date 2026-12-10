using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Mod;

internal static class ModListings
{
    // Inside a transaction. A listing is only inserted under the mod lock, which the scanner and ModProviderInfo also
    // hold while they write listings, so two requests for a new listing do not both insert it.
    public static async Task<ModListingEntity> GetOrCreateListingAsync(IUnitOfWrite unitOfWrite, TenantId tenant, ModProviderType providerType, ModProviderModId providerModId, ModName? name, CancellationToken ct)
    {
        var listing = await FindAsync(unitOfWrite, providerType, providerModId, ct);
        if (listing is not null)
            return listing;

        await ModProcessing.LockModAsync(unitOfWrite, tenant, providerType, providerModId, ct);
        listing = await FindAsync(unitOfWrite, providerType, providerModId, ct);
        if (listing is null)
        {
            listing = ModListingEntity.CreateUngrouped(tenant, providerType, providerModId, name ?? ModName.None);
            unitOfWrite.Add(listing);
        }

        return listing;
    }

    private static Task<ModListingEntity?> FindAsync(IUnitOfWrite unitOfWrite, ModProviderType providerType, ModProviderModId providerModId, CancellationToken ct) =>
        unitOfWrite.Query<ModListingEntity>().FirstOrDefaultAsync(x => x.ModProviderType == providerType && x.ProviderModId == providerModId, ct);

    public static async Task<ModId> UpsertAsync(IUnitOfWrite unitOfWrite, TenantId tenant, ModProviderType providerType, ModProviderModId providerModId, ModName name, CancellationToken ct)
    {
        var listing = await GetOrCreateListingAsync(unitOfWrite, tenant, providerType, providerModId, name, ct);

        listing.ConfirmApiOwnership(name);

        var modId = ModGrouping.EnsureMod(unitOfWrite, listing);

        await unitOfWrite.SaveChangesAsync(ct);

        return modId;
    }

    // Ownership is recorded as an integration link on the listing (keyed on the login identity), matching the per-mod
    // link flow, so imported ownership cascades away with the integration on disconnect instead of lingering as an
    // account-level mod link.
    public static async Task<ModId> UpsertAndLinkAsync(
        IUnitOfWrite unitOfWrite,
        TenantId tenant,
        IntegrationType integrationType,
        IntegrationUserId integrationUserId,
        ModProviderType providerType,
        ModProviderModId providerModId,
        ModName name,
        AppUserId createdBy,
        Instant createdAt,
        CancellationToken ct)
    {
        var modId = await UpsertAsync(unitOfWrite, tenant, providerType, providerModId, name, ct);

        await unitOfWrite.AddOrIgnoreAsync(IntegrationLinkedListingEntity.Create(
            tenant, integrationType, integrationUserId,
            providerType, providerModId, AppUserToModLinkType.ByAPIConfirmation,
            createdBy, createdAt), ct);

        return modId;
    }
}