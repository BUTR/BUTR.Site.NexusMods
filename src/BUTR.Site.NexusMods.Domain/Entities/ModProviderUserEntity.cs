using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Building block
/// </summary>
public sealed partial class ModProviderUserEntity : EntityWithEvents
{
    public static ModProviderUserEntity Create(ModProviderType type, ModProviderUserId userId, string? name = null) => new()
    {
        ModProviderType = type,
        UserId = userId,
        Name = name,
    };

    public static ModProviderUserEntity CreateNexusModsUser(NexusModsUserId modId, NexusModsUserName? name = null) => new()
    {
        ModProviderType = ModProviderType.NexusModsMod,
        UserId = modId,
        Name = name?.Value,
    };

    public static ModProviderUserEntity CreateSteamUser(SteamUserId modId, string? name = null) => new()
    {
        ModProviderType = ModProviderType.SteamWorkshopItem,
        UserId = modId,
        Name = name,
    };

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderUserId UserId { get; init; }

    public string? Name { get; private set; }

    public void Rename(string name)
    {
        if (Name == name) return;

        var oldName = Name;
        Name = name;
        AddDomainEvent(new ModProviderUserRenamedEvent(this, oldName));
    }

    private readonly List<ModProviderUserLinkedModEntity> _linkedMods = [];
    public IReadOnlyCollection<ModProviderUserLinkedModEntity> LinkedMods => _linkedMods;
}