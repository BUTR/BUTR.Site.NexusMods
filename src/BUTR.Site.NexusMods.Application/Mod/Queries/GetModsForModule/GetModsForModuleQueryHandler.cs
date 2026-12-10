using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsForModule;

internal sealed class GetModsForModuleQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetModsForModuleQuery, ModsForModuleModel>
{
    public async ValueTask<Result<ModsForModuleModel?>> Handle(GetModsForModuleQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var links = unitOfRead.Query<ModLinkedModuleEntity>().Where(x => x.ModuleId == query.ModuleId);
        var total = await links.CountAsync(ct);
        if (total == 0)
            return new ModsForModuleModel { Total = 0, Mods = [] };

        var rows = await FirstLinks(links).ToListAsync(ct);
        return new ModsForModuleModel
        {
            Total = total,
            Mods = rows.ConvertAll(x => x with
            {
                Name = string.IsNullOrEmpty(x.Name) ? null : x.Name,
                Url = ModPageUrl.Of(tenant, x.Provider, x.ModId, string.IsNullOrEmpty(x.Name) ? null : x.Name),
            }).ToArray(),
        };
    }

    // ByStaff (1) is confirmed, ByUnverifiedFileExposure (2) a candidate: staff links first, then the oldest link.
    internal static IQueryable<ModForModuleModel> FirstLinks(IQueryable<ModLinkedModuleEntity> links) => links
        .OrderBy(x => x.LinkType)
        .ThenBy(x => x.CreatedAt)
        .ThenBy(x => x.ModProviderType)
        .ThenBy(x => x.ModId)
        .Take(GetModsForModuleQuery.Limit)
        .Select(x => new ModForModuleModel
        {
            Provider = x.ModProviderType,
            ModId = (string) x.ModId,
            Name = (string) x.Listing.Name,
            LinkType = x.LinkType,
            LinkedAt = x.CreatedAt,
            Url = null,
        });
}
