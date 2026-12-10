using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class ModListingEntity : ITenantEntity
{
    public static ModListingEntity CreateUngrouped(TenantId tenant, ModProviderType provider, ModProviderModId providerModId) =>
        CreateUngrouped(tenant, provider, providerModId, ModName.None);

    public static ModListingEntity CreateUngrouped(TenantId tenant, ModProviderType provider, ModProviderModId providerModId, ModName name) => new()
    {
        TenantId = tenant,
        ModProviderType = provider,
        ProviderModId = providerModId,
        ModId = null,
        LinkType = ModListingLinkType.BySystem,
        Name = name,
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderModId ProviderModId { get; init; }

    // Which internal mod this listing belongs to. Null = ungrouped. Re-pointed on group/merge/split.
    // Kept in lockstep with Mod via GroupInto/Ungroup; never set one without the other.
    public ModId? ModId { get; private set; }

    public ModListingLinkType LinkType { get; private set; }

    public ModName Name { get; private set; }

    public Instant CreatedAt { get; init; }
    public Instant? UpdatedAt { get; set; }

    public ModEntity? Mod { get; private set; }

    /// <summary>Groups this listing under <paramref name="mod"/> (FK and navigation move together).</summary>
    public void GroupInto(ModEntity mod)
    {
        if (mod.TenantId != TenantId)
            throw new InvalidInputException("Cannot group a listing under a mod from a different tenant.");
        Mod = mod;
        ModId = mod.Id;
    }

    /// <summary>Detaches this listing from its mod; it reverts to an ungrouped scanner row.</summary>
    public void Ungroup()
    {
        Mod = null;
        ModId = null;
        LinkType = ModListingLinkType.BySystem;
    }

    public void SetProviderName(ModName name) => Name = name;

    public void SetLinkType(ModListingLinkType linkType) => LinkType = linkType;

    public void ConfirmApiOwnership(ModName name)
    {
        Name = name;
        if (LinkType == ModListingLinkType.BySystem)
            LinkType = ModListingLinkType.ByAPIConfirmation;
    }

    private readonly List<ModLinkedModuleEntity> _linkedModules = [];
    public IReadOnlyCollection<ModLinkedModuleEntity> LinkedModules => _linkedModules;

    private readonly List<ModProviderUserLinkedModEntity> _linkedProviderUsers = [];
    public IReadOnlyCollection<ModProviderUserLinkedModEntity> LinkedProviderUsers => _linkedProviderUsers;

    private readonly List<ModToReleaseEntity> _manifestsFromReleases = [];
    public IReadOnlyCollection<ModToReleaseEntity> ManifestsFromReleases => _manifestsFromReleases;

    private readonly List<IntegrationLinkedListingEntity> _integrationLinks = [];
    public IReadOnlyCollection<IntegrationLinkedListingEntity> IntegrationLinks => _integrationLinks;
}