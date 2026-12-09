using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsDistributedByOthersPaginated;

internal sealed class GetModsDistributedByOthersPaginatedQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetModsDistributedByOthersPaginatedQuery, DistributedByOtherModel>
{
    public async ValueTask<Result<Paging<DistributedByOtherModel>?>> Handle(GetModsDistributedByOthersPaginatedQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var usedModuleIds = await UserModAccess.UsedModuleIdsAsync(unitOfRead, userId, ct);

        var userModIds = await UserModAccess.LinkedModIds(unitOfRead, userId).ToListAsync(ct);

        var providers = query.Provider is { } p
            ? new[] { p }
            : new[] { ModProviderType.NexusModsMod, ModProviderType.SteamWorkshopItem };

        var dbQuery = unitOfRead.Query<ModListingEntity>()
            .Where(l => providers.Contains(l.ModProviderType))
            .Where(l => !((l.ModId != null && userModIds.Contains(l.ModId.Value))
                || l.IntegrationLinks.Any(il => il.Integration.UserId == userId)))
            .Where(l => l.LinkedModules.Any(m => usedModuleIds.Contains(m.ModuleId)))
            .Select(l => new DistributedByOtherModel
            {
                Provider = l.ModProviderType,
                ProviderModId = l.ProviderModId,
                Name = (string) l.Name,
                ModuleIds = l.LinkedModules
                    .Where(m => usedModuleIds.Contains(m.ModuleId))
                    .Select(m => (string) m.ModuleId)
                    .ToArray(),
            });

        var result = await dbQuery.PagingAsync(query, x => x.ProviderModId, x => new { x.Provider, x.ProviderModId }, ct);
        return result;
    }
}