using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod;

internal readonly record struct GroupedOwnedListing(TenantId TenantId, ModId ModId, ModProviderType ProviderType, ModProviderModId ProviderModId, ModName Name);

internal static class ModDisconnect
{
    public static async Task<IReadOnlyList<GroupedOwnedListing>> GroupedOwnedListingsAsync(
        IQueryable<IntegrationLinkedListingEntity> links,
        IQueryable<ModListingEntity> listings,
        IntegrationType integrationType,
        IntegrationUserId integrationUserId,
        CancellationToken ct)
    {
        return await (from il in links
                      where il.IntegrationType == integrationType && il.IntegrationUserId == integrationUserId
                      join l in listings on new { il.TenantId, il.ModProviderType, il.ProviderModId } equals new { l.TenantId, l.ModProviderType, l.ProviderModId }
                      where l.ModId != null
                      select new GroupedOwnedListing(l.TenantId, l.ModId!.Value, l.ModProviderType, l.ProviderModId, l.Name))
            .ToListAsync(ct);
    }

    public readonly record struct ListingKey(TenantId TenantId, ModProviderType ProviderType, ModProviderModId ProviderModId);

    public sealed record ListingNode
    {
        public required ListingKey Key { get; init; }
        public required bool CoOwned { get; init; }
    }

    public sealed record ModNode
    {
        public required ModId ModId { get; init; }
        public required bool HasDirectUserLink { get; init; }
        public required IReadOnlyList<ListingNode> OwnedListings { get; init; }
        public required int TotalListingCount { get; init; }
    }

    public sealed record DissolutionPlan
    {
        public required IReadOnlyList<ListingKey> ListingsToUngroup { get; init; }
        public required IReadOnlyList<ModId> ModsToDelete { get; init; }
    }

    public static DissolutionPlan PlanDissolution(IReadOnlyList<ModNode> mods)
    {
        var toUngroup = new List<ListingKey>();
        var toDelete = new List<ModId>();

        foreach (var mod in mods)
        {
            if (mod.HasDirectUserLink)
                continue; // Directly shared: grouping stays intact; the departing user loses access via the cascade.

            var ungroupHere = mod.OwnedListings.Where(l => !l.CoOwned).ToArray();
            foreach (var l in ungroupHere)
                toUngroup.Add(l.Key);

            if (ungroupHere.Length > 0 && ungroupHere.Length == mod.TotalListingCount)
                toDelete.Add(mod.ModId);
        }

        return new DissolutionPlan { ListingsToUngroup = toUngroup, ModsToDelete = toDelete };
    }
}