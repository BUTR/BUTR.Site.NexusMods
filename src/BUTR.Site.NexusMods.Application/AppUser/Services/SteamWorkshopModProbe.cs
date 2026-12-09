using BUTR.Site.NexusMods.Application.AppUser.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Shared.Helpers;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

[ScopedService<IModProbe<SteamWorkshopModId>>]
internal sealed class SteamWorkshopModProbe(
    ICurrentUserService userService,
    ISteamAPIClient steamAPIClient,
    IUnitOfWorkFactory unitOfWorkFactory) : IModProbe<SteamWorkshopModId>
{
    public async Task<Result?> ProbeUpsertAndAuthorizeAsync(SteamWorkshopModId modId, LinkModContext context, bool requireCallerOwnership, CancellationToken ct)
    {
        if (await steamAPIClient.GetWorkshopInfoAsync(modId, ct) is not { } modInfo)
            return new NotFoundException("Mod not found");

        if (TenantUtils.FromTenantToSteamWorkshopAppIds(context.Tenant).All(x => modInfo.AppId != x))
            return new InvalidInputException("Mod does not belong to this tenant!");

        if (!context.Role.IsStaff() && (context.CallerUserId != context.TargetUserId || (requireCallerOwnership && (userService.SteamUserId is not { } steamUserId || modInfo.UserId != steamUserId))))
            return new AccessDeniedException("User does not have access to the mod!");

        await ModProviderInfo.UpsertSteamAsync(unitOfWorkFactory, context.Tenant, modInfo.ModId, modInfo.Name, modInfo.UserId, null, ct);

        return null;
    }
}