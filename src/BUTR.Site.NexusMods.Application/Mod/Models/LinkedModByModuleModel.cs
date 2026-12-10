using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record LinkedModByModuleModel
{
    public required ModuleId ModuleId { get; init; }
    public required LinkedModModel[] Mods { get; init; }
}