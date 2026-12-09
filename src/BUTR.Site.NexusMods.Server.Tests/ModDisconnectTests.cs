using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

// Guards the disconnect dissolution policy: which owned listings revert to scanner rows and which now-empty mods get
// deleted. The listing leaves the user's mods via the cascading link removal regardless; this only cleans up aggregates
// owned solely by the departing user, without touching co-owned listings or directly-shared mods.
public sealed class ModDisconnectTests
{
    private static ModId NewModId() => ModId.From(Guid.NewGuid());

    private static ModDisconnect.ListingKey Key(string providerModId) =>
        new(TenantId.Bannerlord, ModProviderType.SteamWorkshopItem, ModProviderModId.From(providerModId));

    private static ModDisconnect.ListingNode Owned(string providerModId, bool coOwned = false) =>
        new() { Key = Key(providerModId), CoOwned = coOwned };

    private static ModDisconnect.ModNode Mod(ModId id, bool hasDirectUserLink, int totalListingCount, params ModDisconnect.ListingNode[] owned) =>
        new() { ModId = id, HasDirectUserLink = hasDirectUserLink, TotalListingCount = totalListingCount, OwnedListings = owned };

    [Fact]
    public void SoleOwnedOnlyListing_IsUngrouped_AndItsEmptyModIsDeleted()
    {
        var modId = NewModId();
        var plan = ModDisconnect.PlanDissolution(new[] { Mod(modId, hasDirectUserLink: false, totalListingCount: 1, Owned("100")) });

        Assert.Equal(new[] { Key("100") }, plan.ListingsToUngroup);
        Assert.Equal(new[] { modId }, plan.ModsToDelete);
    }

    [Fact]
    public void CoOwnedListing_StaysGrouped_AndModIsNotDeleted()
    {
        var plan = ModDisconnect.PlanDissolution(new[] { Mod(NewModId(), hasDirectUserLink: false, totalListingCount: 1, Owned("100", coOwned: true)) });

        Assert.Empty(plan.ListingsToUngroup);
        Assert.Empty(plan.ModsToDelete);
    }

    [Fact]
    public void DirectlySharedMod_IsLeftIntact()
    {
        var plan = ModDisconnect.PlanDissolution(new[] { Mod(NewModId(), hasDirectUserLink: true, totalListingCount: 1, Owned("100")) });

        Assert.Empty(plan.ListingsToUngroup);
        Assert.Empty(plan.ModsToDelete);
    }

    [Fact]
    public void ModWithAnotherListingItDoesNotOwn_UngroupsOwnedListing_ButKeepsMod()
    {
        // The mod has two listings; the departing integration owns only one. Ungroup that one, but the mod survives.
        var plan = ModDisconnect.PlanDissolution(new[] { Mod(NewModId(), hasDirectUserLink: false, totalListingCount: 2, Owned("100")) });

        Assert.Equal(new[] { Key("100") }, plan.ListingsToUngroup);
        Assert.Empty(plan.ModsToDelete);
    }

    [Fact]
    public void ModWhoseListingsAreAllSoleOwned_UngroupsAll_AndDeletesMod()
    {
        var modId = NewModId();
        var plan = ModDisconnect.PlanDissolution(new[] { Mod(modId, hasDirectUserLink: false, totalListingCount: 2, Owned("100"), Owned("101")) });

        Assert.Equal(new HashSet<ModDisconnect.ListingKey> { Key("100"), Key("101") }, plan.ListingsToUngroup.ToHashSet());
        Assert.Equal(new[] { modId }, plan.ModsToDelete);
    }

    [Fact]
    public void ModWithSoleAndCoOwnedListings_UngroupsOnlySole_AndKeepsMod()
    {
        // Only the sole-owned listing dissolves; the co-owned one stays, so the mod is not emptied.
        var plan = ModDisconnect.PlanDissolution(new[] { Mod(NewModId(), hasDirectUserLink: false, totalListingCount: 2, Owned("100"), Owned("101", coOwned: true)) });

        Assert.Equal(new[] { Key("100") }, plan.ListingsToUngroup);
        Assert.Empty(plan.ModsToDelete);
    }

    [Fact]
    public void NoOwnedMods_ProducesEmptyPlan()
    {
        var plan = ModDisconnect.PlanDissolution(Array.Empty<ModDisconnect.ModNode>());

        Assert.Empty(plan.ListingsToUngroup);
        Assert.Empty(plan.ModsToDelete);
    }
}