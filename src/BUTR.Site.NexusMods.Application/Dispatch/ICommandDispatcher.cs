using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Dispatch;

public interface ICommandDispatcher
{
    ValueTask<Result> SendAsync(IAppCommand command, CancellationToken ct = default);
    ValueTask<Result<TResult?>> SendAsync<TResult>(IAppCommand<TResult> command, CancellationToken ct = default);
}