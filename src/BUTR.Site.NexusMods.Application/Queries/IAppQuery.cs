using BUTR.Site.NexusMods.Domain.Results;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Queries;

public interface IAppQuery<TResult> : IQuery<Result<TResult?>>;