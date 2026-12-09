using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying.Paging;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Queries;

public interface IPagingQueryHandler<in TQuery, TResponse> : IQueryHandler<TQuery, Result<Paging<TResponse>?>>
    where TQuery : PagingQuery<TResponse>
    where TResponse : notnull;