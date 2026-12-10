using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleIds;

public sealed record GetModuleIdsQuery(
    string ModuleId) : IAppQuery<List<ModuleId>>;