using BUTR.Site.NexusMods.Domain.Enums;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record ModsForModuleModel
{
    /// <summary>Every link of the module; <see cref="Mods"/> holds at most the first <c>GetModsForModuleQuery.Limit</c>.</summary>
    public required int Total { get; init; }
    public required ModForModuleModel[] Mods { get; init; }
}

public sealed record ModForModuleModel
{
    public required ModProviderType Provider { get; init; }
    public required string ModId { get; init; }
    public required string? Url { get; init; }
    public required string? Name { get; init; }
    public required ModToModuleLinkType LinkType { get; init; }
    public required Instant LinkedAt { get; init; }
}
