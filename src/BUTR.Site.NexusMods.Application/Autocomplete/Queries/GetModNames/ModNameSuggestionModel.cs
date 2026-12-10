using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModNames;

public sealed record ModNameSuggestionModel(
    string Name,
    ModProviderType Provider,
    string ModPair);