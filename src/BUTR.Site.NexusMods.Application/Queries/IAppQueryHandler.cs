using BUTR.Site.NexusMods.Domain.Results;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Queries;

public interface IAppQueryHandler<in TQuery, TResponse> : IQueryHandler<TQuery, Result<TResponse?>>
    where TQuery : IQuery<Result<TResponse?>>;