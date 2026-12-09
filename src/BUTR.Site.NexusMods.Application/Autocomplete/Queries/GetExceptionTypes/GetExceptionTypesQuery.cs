using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetExceptionTypes;

public sealed record GetExceptionTypesQuery(
    string ExceptionType) : IAppQuery<List<ExceptionTypeId>?>;