using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetLinkedModulesPaginated;

internal sealed class GetLinkedModulesPaginatedQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetLinkedModulesPaginatedQuery, ManuallyLinkedUserModulesModel>
{
    public async ValueTask<Result<Paging<ManuallyLinkedUserModulesModel>?>> Handle(GetLinkedModulesPaginatedQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var dbQuery = unitOfRead.Query<AppUserLinkedModuleEntity>()
            .Where(x => x.LinkType == query.LinkType)
            .GroupBy(x => new { x.UserId, x.User.Username })
            .Select(x => new ManuallyLinkedUserModulesModel
            {
                NexusModsUserId = x.Key.UserId,
                // Plain string: the paging sort boxes the property, which EF cannot translate for a Vogen value.
                NexusModsUsername = x.Key.Username ?? string.Empty,
                ModuleIds = x.Select(y => (string) y.ModuleId).ToArray(),
            });

        var result = await dbQuery.PagingAsync(query, x => x.NexusModsUserId, ct);
        return result;
    }
}