using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record OwnModulesModel
{
    public required OwnModModel[] Mods { get; init; }

    /// <summary>Modules linked to the account itself rather than through one of its mods.</summary>
    public required string[] DirectModuleIds { get; init; }

    /// <summary>Every module id of <see cref="Mods"/> and <see cref="DirectModuleIds"/>, distinct and sorted.</summary>
    public required string[] ModuleIds { get; init; }
}

public sealed record OwnModModel
{
    public required ModProviderType Provider { get; init; }
    public required string ModId { get; init; }
    public required string? Name { get; init; }
    public required string? Url { get; init; }
    public required string[] ModuleIds { get; init; }
}
