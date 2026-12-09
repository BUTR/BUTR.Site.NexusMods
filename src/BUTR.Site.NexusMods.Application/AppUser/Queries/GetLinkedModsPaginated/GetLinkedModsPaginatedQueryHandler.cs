using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetLinkedModsPaginated;

internal sealed class GetLinkedModsPaginatedQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetLinkedModsPaginatedQuery, ManuallyLinkedModUsersModel>
{
    public async ValueTask<Result<Paging<ManuallyLinkedModUsersModel>?>> Handle(GetLinkedModsPaginatedQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var dbQuery = unitOfRead.Query<AppUserLinkedModEntity>()
            .Where(x => x.UserId == userId && x.LinkType == AppUserToModLinkType.ByAPIConfirmation && x.Mod.Listings.Any(l => l.ModProviderType == query.ModProviderType))
            .Select(x => new ManuallyLinkedModUsersModel
            {
                ModId = x.Mod.Listings.Where(l => l.ModProviderType == query.ModProviderType).Select(l => l.ProviderModId).First(),
                NexusModsUsers = x.Mod.LinkedUsers.Select(y => new AppUserModel
                {
                    AppUserId = y.UserId,
                    Name = string.Empty,
                }).ToArray(),
            });

        var result = await dbQuery.PagingAsync(query, x => x.ModId, ct);
        return result;
    }
}