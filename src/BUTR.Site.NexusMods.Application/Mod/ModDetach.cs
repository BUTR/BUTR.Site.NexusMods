using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod;

internal readonly record struct StraddlingListing(TenantId TenantId, ModId ModId, ModProviderType ProviderType, ModProviderModId ProviderModId, ModName Name);

internal static class ModDetach
{
    public static async Task<IReadOnlyList<StraddlingListing>> StraddlingListingsAsync(
        IQueryable<IntegrationLinkedListingEntity> links,
        IQueryable<ModListingEntity> listings,
        IntegrationType integrationType,
        IntegrationUserId integrationUserId,
        CancellationToken ct)
    {
        var owned = await (from il in links
                           where il.IntegrationType == integrationType && il.IntegrationUserId == integrationUserId
                           join l in listings on new { il.TenantId, il.ModProviderType, il.ProviderModId } equals new { l.TenantId, l.ModProviderType, l.ProviderModId }
                           where l.ModId != null
                           select new { l.TenantId, ModId = l.ModId!.Value, l.ModProviderType, l.ProviderModId, l.Name })
            .ToListAsync(ct);
        if (owned.Count == 0)
            return [];

        var modIds = owned.Select(x => x.ModId).Distinct().ToList();
        var allInMods = await listings
            .Where(l => l.ModId != null && modIds.Contains(l.ModId!.Value))
            .Select(l => new { ModId = l.ModId!.Value, l.ModProviderType, l.ProviderModId })
            .ToListAsync(ct);

        var ownedKeys = owned.Select(x => (x.ModId, x.ModProviderType, x.ProviderModId)).ToHashSet();
        var mixedModIds = allInMods
            .GroupBy(x => x.ModId)
            .Where(g => g.Any(x => !ownedKeys.Contains((x.ModId, x.ModProviderType, x.ProviderModId))))
            .Select(g => g.Key)
            .ToHashSet();

        return owned
            .Where(x => mixedModIds.Contains(x.ModId))
            .Select(x => new StraddlingListing(x.TenantId, x.ModId, x.ModProviderType, x.ProviderModId, x.Name))
            .ToList();
    }
}