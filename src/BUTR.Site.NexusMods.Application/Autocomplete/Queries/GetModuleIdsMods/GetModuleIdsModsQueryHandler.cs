using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleIdsMods;

internal sealed class GetModuleIdsModsQueryHandler(IAutocompleteService autocompleteService)
    : AutocompleteStartsWithQueryHandlerBase<GetModuleIdsModsQuery, ModLinkedModuleEntity, ModuleId>(autocompleteService)
{
    protected override Expression<Func<ModLinkedModuleEntity, ModuleId>> Property => x => x.ModuleId;
    protected override string GetSearch(GetModuleIdsModsQuery query) => query.ModuleId;
    protected override ModuleId From(string value) => ModuleId.From(value);
}