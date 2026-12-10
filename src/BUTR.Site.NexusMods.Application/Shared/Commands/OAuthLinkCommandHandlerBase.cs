using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Shared.Commands;

internal abstract class OAuthLinkCommandHandlerBase<TCommand, TConfig>(
    ICurrentUserService userService,
    IIntegrationService integrationService,
    IAccountMergeService accountMergeService) : IAppCommandHandler<TCommand, LinkIntegrationResultModel>
    where TCommand : IOAuthLinkCommand
    where TConfig : class
{
    protected abstract JsonTypeInfo<TConfig> ConfigTypeInfo { get; }

    protected abstract Task<(IntegrationUserId Id, TConfig Config)?> ExchangeAndBuildAsync(TCommand command, CancellationToken ct);

    protected virtual ValueTask<Result?> OnLinkedAsync(AppUserId userId, TConfig config, CancellationToken ct) => new((Result?) null);

    public async ValueTask<Result<LinkIntegrationResultModel?>> Handle(TCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;

        if (await ExchangeAndBuildAsync(command, ct) is not { } built)
            return new FailureException("Failed to link!");
        var (integrationUserId, config) = built;

        if (await accountMergeService.TryResolveConflictAsync(integrationService, integrationUserId, userId, command.Merge, ct) is { } conflict)
            return conflict;

        await integrationService.InitializeIntegration(userId, integrationUserId, config, ConfigTypeInfo, [], ct);

        if (await OnLinkedAsync(userId, config, ct) is { } shortCircuit)
            return shortCircuit;

        return LinkIntegrationResultModel.Success();
    }
}