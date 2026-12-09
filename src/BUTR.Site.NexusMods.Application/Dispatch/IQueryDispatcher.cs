using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Dispatch;

public interface IQueryDispatcher
{
    ValueTask<Result<TResult?>> QueryAsync<TResult>(IAppQuery<TResult> query, CancellationToken ct = default);
}