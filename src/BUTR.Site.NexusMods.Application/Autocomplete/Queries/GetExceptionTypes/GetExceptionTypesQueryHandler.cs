using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetExceptionTypes;

internal sealed class GetExceptionTypesQueryHandler(IAutocompleteService autocompleteService)
    : AutocompleteStartsWithQueryHandlerBase<GetExceptionTypesQuery, CrashReportToExceptionTypeEntity, ExceptionTypeId>(autocompleteService)
{
    protected override Expression<Func<CrashReportToExceptionTypeEntity, ExceptionTypeId>> Property => x => x.ExceptionTypeId;
    protected override string GetSearch(GetExceptionTypesQuery query) => query.ExceptionType;
    protected override ExceptionTypeId From(string value) => ExceptionTypeId.From(value);
}