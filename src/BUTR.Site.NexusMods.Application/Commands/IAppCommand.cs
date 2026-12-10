using BUTR.Site.NexusMods.Domain.Results;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Commands;

public interface IAppCommand : ICommand<Result>;

public interface IAppCommand<TResult> : ICommand<Result<TResult?>>;