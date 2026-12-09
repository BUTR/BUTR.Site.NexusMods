using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Shared.Commands;

internal abstract class RemoveIntegrationCommandHandlerBase<TCommand>(
    ICurrentUserService userService,
    IIntegrationService integrationService) : IAppCommandHandler<TCommand>
    where TCommand : IAppCommand
{
    protected ICurrentUserService UserService { get; } = userService;
    protected IIntegrationService IntegrationService { get; } = integrationService;

    protected virtual ValueTask<Result?> OnBeforeRemoveAsync(AppUserId userId, CancellationToken ct) => new((Result?) null);

    public async ValueTask<Result> Handle(TCommand command, CancellationToken ct)
    {
        var userId = UserService.UserId;

        if (await OnBeforeRemoveAsync(userId, ct) is { } shortCircuit)
            return shortCircuit;

        await IntegrationService.RemoveIntegration(userId, ct);

        return Result.Success();
    }
}