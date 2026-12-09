using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod;

internal static class ModProviderInfo
{
    public static Task UpsertNexusModsAsync(
        IUnitOfWorkFactory unitOfWorkFactory, TenantId tenant, NexusModsModId modId, string modName,
        NexusModsUserId ownerId, NexusModsUserName ownerName, CancellationToken ct)
    {
        var owner = ModProviderUserEntity.CreateNexusModsUser(ownerId, ownerName);
        return UpsertAsync(unitOfWorkFactory, tenant, ModProviderType.NexusModsMod, modId, ModNames.FromProvider(modName), owner, ownerName.Value, ct);
    }

    public static Task UpsertSteamAsync(
        IUnitOfWorkFactory unitOfWorkFactory, TenantId tenant, SteamWorkshopModId modId, string modName,
        SteamUserId ownerId, string? ownerName, CancellationToken ct)
    {
        var owner = ModProviderUserEntity.CreateSteamUser(ownerId, ownerName);
        return UpsertAsync(unitOfWorkFactory, tenant, ModProviderType.SteamWorkshopItem, modId, ModNames.FromProvider(modName), owner, ownerName, ct);
    }

    public static async Task UpsertAsync(
        IUnitOfWorkFactory unitOfWorkFactory, TenantId tenant, ModProviderType providerType,
        ModProviderModId providerModId, ModName modName, ModProviderUserEntity owner, string? ownerName, CancellationToken ct)
    {
        var listing = ModListingEntity.CreateUngrouped(tenant, providerType, providerModId, modName);

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await ModProcessing.LockModAsync(unitOfWrite, tenant, providerType, providerModId, ct2);

            if (ownerName is not null)
            {
                var existingOwner = await unitOfWrite.Query<ModProviderUserEntity>()
                    .FirstOrDefaultAsync(x => x.ModProviderType == providerType && x.UserId == owner.UserId, ct2);
                existingOwner?.Rename(ownerName);
            }

            var existingListing = await unitOfWrite.Query<ModListingEntity>()
                .FirstOrDefaultAsync(x => x.ModProviderType == providerType && x.ProviderModId == providerModId, ct2);
            existingListing?.SetProviderName(modName);

            await unitOfWrite.AddOrIgnoreAsync(ModProviderUserLinkedModEntity.Create(owner, listing, AppUserToModLinkType.ByAPIConfirmation), ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
    }
}