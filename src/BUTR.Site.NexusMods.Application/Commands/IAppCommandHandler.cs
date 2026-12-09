using BUTR.Site.NexusMods.Domain.Results;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Commands;

public interface IAppCommandHandler<in TCommand> : ICommandHandler<TCommand, Result>
    where TCommand : ICommand<Result>;

public interface IAppCommandHandler<in TCommand, TResponse> : ICommandHandler<TCommand, Result<TResponse?>>
    where TCommand : ICommand<Result<TResponse?>>;