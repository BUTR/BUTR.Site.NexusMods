using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Results;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Dispatch;

[ScopedService<ICommandDispatcher>]
internal sealed class CommandDispatcher(IMediator mediator) : ICommandDispatcher
{
    public ValueTask<Result> SendAsync(IAppCommand command, CancellationToken ct = default) => mediator.Send(command, ct);
    public ValueTask<Result<TResult?>> SendAsync<TResult>(IAppCommand<TResult> command, CancellationToken ct = default) => mediator.Send(command, ct);
}