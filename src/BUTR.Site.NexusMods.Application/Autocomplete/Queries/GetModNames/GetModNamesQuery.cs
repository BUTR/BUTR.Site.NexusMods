using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModNames;

public sealed record GetModNamesQuery(
    string ModName) : IAppQuery<List<ModNameSuggestionModel>?>;