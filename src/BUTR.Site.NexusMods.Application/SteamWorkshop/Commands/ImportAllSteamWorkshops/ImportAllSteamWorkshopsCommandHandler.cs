using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ImportAllSteamWorkshops;

internal sealed class ImportAllSteamWorkshopsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    ISteamAPIClient steamAPIClient,
    TimeProvider timeProvider) : IAppCommandHandler<ImportAllSteamWorkshopsCommand>
{
    public async ValueTask<Result> Handle(ImportAllSteamWorkshopsCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;

        if (userService.SteamUserId is not { } steamUserId)
            return new AccessDeniedException("User does not have a linked Steam account!");

        IntegrationUserId integrationUserId = steamUserId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            foreach (var steamAppId in TenantUtils.FromTenantToSteamWorkshopAppIds(tenant))
            {
                foreach (var steamWorkshopItemInfo in await steamAPIClient.GetAllOwnedWorkshopItemAsync(steamUserId, steamAppId, ct2))
                {
                    ModProviderModId providerModId = steamWorkshopItemInfo.ModId;

                    await ModListings.UpsertAndLinkAsync(unitOfWrite, tenant, IntegrationType.Steam, integrationUserId, ModProviderType.SteamWorkshopItem, providerModId, ModNames.FromProvider(steamWorkshopItemInfo.Name), userId, timeProvider.GetCurrentInstant(), ct2);
                }
            }

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}