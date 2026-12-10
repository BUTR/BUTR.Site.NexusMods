using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsForModule;

/// <summary>The mods linked to one module id, over every provider and link type.</summary>
public sealed record GetModsForModuleQuery(ModuleId ModuleId) : IAppQuery<ModsForModuleModel>
{
    public const int Limit = 20;
}
