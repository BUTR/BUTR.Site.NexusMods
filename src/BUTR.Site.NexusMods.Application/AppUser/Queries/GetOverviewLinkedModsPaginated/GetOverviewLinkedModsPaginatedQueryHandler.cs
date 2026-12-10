using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetOverviewLinkedModsPaginated;

internal sealed class GetOverviewLinkedModsPaginatedQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetOverviewLinkedModsPaginatedQuery, OverviewLinkedModsModel>
{
    public async ValueTask<Result<Paging<OverviewLinkedModsModel>?>> Handle(GetOverviewLinkedModsPaginatedQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var dbQuery = unitOfRead.Query<AppUserEntity>()
            .Where(x => x.Id == userId)
            .SelectMany(x => x.LinkedMods)
            .Select(x => x.Mod)
            .Where(x => x.Listings.Any(l => l.ModProviderType == query.ModProviderType))
            .Select(x => new OverviewLinkedModsModel
            {
                ModId = x.Listings.Where(l => l.ModProviderType == query.ModProviderType).Select(l => l.ProviderModId).First(),
                Name = (string) x.Name,
                OwnerUserIds = x.LinkedUsers.Where(y => y.UserId != userId && y.LinkType == AppUserToModLinkType.ByAPIConfirmation).Select(y => (Guid) y.UserId).ToArray(),
                AllowedUserIds = x.LinkedUsers.Where(y => y.UserId != userId && (y.LinkType == AppUserToModLinkType.ByAPIConfirmation || y.LinkType == AppUserToModLinkType.ByStaff)).Select(y => (Guid) y.UserId).ToArray(),
                ManuallyLinkedUserIds = x.LinkedUsers.Where(y => y.UserId != userId && y.LinkType == AppUserToModLinkType.ByStaff).Select(y => (Guid) y.UserId).ToArray(),
                ManuallyLinkedModuleIds = x.Listings.SelectMany(l => l.LinkedModules).Where(y => y.LinkType == ModToModuleLinkType.ByStaff).Select(y => (string) y.ModuleId).ToArray(),
                KnownModuleIds = x.Listings.SelectMany(l => l.LinkedModules).Where(y => y.LinkType == ModToModuleLinkType.ByUnverifiedFileExposure).Select(y => (string) y.ModuleId).ToArray(),
            });

        var result = await dbQuery.PagingAsync(query, x => x.ModId, ct);
        return result;
    }
}