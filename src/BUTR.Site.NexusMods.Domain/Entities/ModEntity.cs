using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Aggregate root.
/// </summary>
public sealed partial class ModEntity : TenantWithEvents
{
    public static ModEntity Create(TenantId tenant, ModName name) => new()
    {
        TenantId = tenant,
        Id = ModId.From(Guid.CreateVersion7()),
        Name = name,
    };

    [IsIdentity]
    public required ModId Id { get; init; }

    // None is the EF sentinel for "let the database sequence assign it"; an uninitialized Vogen struct would throw
    // when EF reads the value while ordering the save batch around the unique (tenant, display_id) index.
    public ModDisplayId DisplayId { get; init; } = ModDisplayId.None;

    public ModName Name { get; private set; }

    public void Rename(ModName name)
    {
        if (Name == name) return;

        var oldName = Name;
        Name = name;
        AddDomainEvent(new ModRenamedEvent(this, oldName));
    }

    /// <summary>
    /// Splits <paramref name="listing"/> off this mod into a brand-new mod, which is returned so the caller
    /// can persist it and copy across ownership links. Re-points the listing (its listing-keyed children
    /// follow) and raises <see cref="ModListingSplitEvent"/>.
    /// </summary>
    public ModEntity SplitOff(ModListingEntity listing)
    {
        if (listing.ModId != Id)
            throw new InvalidInputException("Listing does not belong to this mod.");
        if (_listings.Count <= 1)
            throw new InvalidInputException("Cannot split the only listing of a mod.");

        var newMod = Create(TenantId, listing.Name);
        listing.GroupInto(newMod); // EF fixup moves it out of this mod's listings and onto the new one
        AddDomainEvent(new ModListingSplitEvent(TenantId, Id, newMod.Id, listing.ModProviderType, listing.ProviderModId));
        return newMod;
    }

    /// <summary>
    /// Absorbs every listing of <paramref name="source"/> into this mod and raises <see cref="ModsMergedEvent"/>.
    /// The caller moves ownership links across and deletes the now-empty source.
    /// </summary>
    public void MergeFrom(ModEntity source)
    {
        if (source.TenantId != TenantId)
            throw new InvalidInputException("Cannot merge mods from different tenants.");
        if (source.Id == Id)
            throw new InvalidInputException("Cannot merge a mod into itself.");

        // Most providers allow only one listing per mod; merging mods that share such a provider would break that.
        var sourceUniqueProviders = source._listings.Select(l => l.ModProviderType).Where(p => !p.AllowsMultiplePerMod()).ToHashSet();
        if (_listings.Any(l => sourceUniqueProviders.Contains(l.ModProviderType)))
            throw new InvalidInputException("These mods share a provider that must be unique per mod — a mod can only have one listing from it.");

        // Snapshot first: grouping triggers EF fixup that mutates source.Listings.
        foreach (var listing in source._listings.ToArray())
            listing.GroupInto(this);

        AddDomainEvent(new ModsMergedEvent(TenantId, source.Id, Id));
    }

    private readonly List<ModListingEntity> _listings = [];
    public IReadOnlyCollection<ModListingEntity> Listings => _listings;

    // Mod-level ownership / sharing ("shared with").
    private readonly List<AppUserLinkedModEntity> _linkedUsers = [];
    public IReadOnlyCollection<AppUserLinkedModEntity> LinkedUsers => _linkedUsers;
}