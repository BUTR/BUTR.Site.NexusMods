using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetAvailableModsPaginated;

internal sealed class GetAvailableModsPaginatedQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetAvailableModsPaginatedQuery, AvailableModModel>
{
    public async ValueTask<Result<Paging<AvailableModModel>?>> Handle(GetAvailableModsPaginatedQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var userToModIds = unitOfRead.Query<AppUserLinkedModEntity>()
            .Where(x => x.UserId == userId)
            .SelectMany(x => x.Mod.Listings)
            .Where(l => l.ModProviderType == query.ModProviderType);

        var userToModuleIdsToModIds = unitOfRead.Query<AppUserLinkedModuleEntity>()
            .Where(x => x.UserId == userId)
            .Select(x => x.Module)
            .SelectMany(x => x.LinkedMods)
            .Where(x => x.ModProviderType == query.ModProviderType)
            .Select(x => x.Listing);

        var dbQuery = userToModIds.Union(userToModuleIdsToModIds)
            .Select(x => new AvailableModModel
            {
                ModId = x.ProviderModId,
                Name = (string) x.Name,
            });

        var result = await dbQuery.PagingAsync(query, x => x.ModId, ct);
        return result;
    }
}