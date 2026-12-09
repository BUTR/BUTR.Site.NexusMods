using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.Paging;

public record PagingQuery<TResult> : PagingQuery, IAppQuery<Paging<TResult>?>
    where TResult : notnull;