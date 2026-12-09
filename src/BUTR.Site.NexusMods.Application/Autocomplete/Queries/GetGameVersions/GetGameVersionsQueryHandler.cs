using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetGameVersions;

internal sealed class GetGameVersionsQueryHandler(IAutocompleteService autocompleteService)
    : AutocompleteStartsWithQueryHandlerBase<GetGameVersionsQuery, CrashReportEntity, GameVersion>(autocompleteService)
{
    protected override Expression<Func<CrashReportEntity, GameVersion>> Property => x => x.GameVersion;
    protected override string GetSearch(GetGameVersionsQuery query) => query.GameVersion;
    protected override GameVersion From(string value) => GameVersion.From(value);
}