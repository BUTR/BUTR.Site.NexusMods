using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetLinkedModByModulePaginated;

internal sealed class GetLinkedModByModulePaginatedQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetLinkedModByModulePaginatedQuery, LinkedModByModuleModel>
{
    public async ValueTask<Result<Paging<LinkedModByModuleModel>?>> Handle(GetLinkedModByModulePaginatedQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var dbQuery = unitOfRead.Query<ModLinkedModuleEntity>()
            .Where(x => x.ModProviderType == query.ModProviderType && x.LinkType == query.LinkType)
            .GroupBy(x => new { x.ModuleId })
            .Select(x => new LinkedModByModuleModel
            {
                ModuleId = x.Key.ModuleId,
                Mods = x.Select(y => new LinkedModModel
                {
                    ModId = y.ModId,
                    LinkedAt = y.CreatedAt,
                }).ToArray(),
            });

        var result = await dbQuery.PagingAsync(query, x => x.ModuleId, ct);
        return result;
    }
}