using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleIds;

internal sealed class GetModuleIdsQueryHandler(IAutocompleteService autocompleteService)
    : AutocompleteStartsWithQueryHandlerBase<GetModuleIdsQuery, CrashReportToModuleEntity, ModuleId>(autocompleteService)
{
    protected override Expression<Func<CrashReportToModuleEntity, ModuleId>> Property => x => x.ModuleId;
    protected override string GetSearch(GetModuleIdsQuery query) => query.ModuleId;
    protected override ModuleId From(string value) => ModuleId.From(value);
}