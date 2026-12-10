using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsToModulesPaginated;

#pragma warning disable MSG0003
internal class BaseGetModsToModulesPaginatedQueryHandler<TQuery>(
#pragma warning restore MSG0003
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<TQuery, LinkedModulesByModModel>
    where TQuery : BaseGetModsToModulesPaginatedQuery

{
    public async ValueTask<Result<Paging<LinkedModulesByModModel>?>> Handle(TQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var dbQuery = unitOfRead.Query<ModLinkedModuleEntity>()
            .Where(x => x.ModProviderType == query.ModProviderType && x.LinkType == query.LinkType)
            .GroupBy(x => new { x.ModId })
            .Select(x => new LinkedModulesByModModel
            {
                ModId = x.Key.ModId,
                Name = x.Select(y => (string) y.Listing.Name).First(),
                Modules = x.Select(y => new LinkedModuleModel
                {
                    ModuleId = y.ModuleId,
                    LinkedAt = y.CreatedAt,
                }).ToArray(),
                FirstModuleId = x.Min(y => (string) y.ModuleId)!,
                LastLinkedAt = x.Max(y => y.CreatedAt),
            });

        var result = await dbQuery.PagingAsync(query, x => x.ModId, ct);
        return result;
    }
}