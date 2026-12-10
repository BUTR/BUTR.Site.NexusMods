using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetGameVersions;

public sealed record GetGameVersionsQuery(
    string GameVersion) : IAppQuery<List<GameVersion>?>;