using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Mod;

internal static class ModGrouping
{
    public static ModId EnsureMod(IUnitOfWrite unitOfWrite, ModListingEntity listing)
    {
        if (listing.ModId is { } existing)
            return existing;

        var mod = ModEntity.Create(listing.TenantId, listing.Name);
        unitOfWrite.Add(mod);
        listing.GroupInto(mod);
        return mod.Id;
    }
}