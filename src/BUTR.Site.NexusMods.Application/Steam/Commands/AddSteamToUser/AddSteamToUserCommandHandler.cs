using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.AddSteamToUser;

internal sealed class AddSteamToUserCommandHandler(
    ICurrentUserService currentUserService,
    [FromKeyedServices(IntegrationType.Steam)] IIntegrationService integrationService,
    IAccountMergeService accountMergeService,
    ISteamOwnershipService steamOwnershipService,
    ISteamAPIClient steamAPIClient) : IAppCommandHandler<AddSteamToUserCommand, LinkIntegrationResultModel>
{
    public async ValueTask<Result<LinkIntegrationResultModel?>> Handle(AddSteamToUserCommand command, CancellationToken ct)
    {
        var userId = currentUserService.UserId;

        var (error, steamUserIdOrNull) = await steamOwnershipService.ConfirmLinkIdentityAsync(command.Queries, userId, ct);
        if (error is not null)
            return error;
        var steamUserId = steamUserIdOrNull!.Value;

        if (await accountMergeService.TryResolveConflictAsync(integrationService, steamUserId, userId, command.Merge, ct) is { } conflict)
            return conflict;

        var userInfo = await steamAPIClient.GetUserInfoAsync(steamUserId, ct)
            .OrThrowFailureAsync("Failed to get user info!");

        var ownedTenants = await steamOwnershipService.GetOwnedTenantsAsync(command.Queries, ct);

        await integrationService.InitializeIntegration(userId, userInfo.Id,
            SteamConfiguration.Create(userInfo.Id, userInfo.Username, command.Queries),
            SerializerContext.Default.SteamConfiguration, ownedTenants, ct);

        return LinkIntegrationResultModel.Success();
    }
}