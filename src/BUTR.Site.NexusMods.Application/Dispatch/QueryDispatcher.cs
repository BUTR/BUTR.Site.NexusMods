using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Results;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Dispatch;

[ScopedService<IQueryDispatcher>]
internal sealed class QueryDispatcher(IMediator mediator) : IQueryDispatcher
{
    public ValueTask<Result<TResult?>> QueryAsync<TResult>(IAppQuery<TResult> query, CancellationToken ct = default) => mediator.Send(query, ct);
}