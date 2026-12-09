using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleIdsMods;

public sealed record GetModuleIdsModsQuery(
    string ModuleId) : IAppQuery<List<ModuleId>>;