using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetUserModsPaginated;

internal sealed class GetUserModsPaginatedQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IPagingQueryHandler<GetUserModsPaginatedQuery, ModModel>
{
    public async ValueTask<Result<Paging<ModModel>?>> Handle(GetUserModsPaginatedQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var modIdsOfUser = UserModAccess.LinkedModIds(unitOfRead, userId);

        var modsQuery = unitOfRead.Query<ModEntity>()
            .Where(m => modIdsOfUser.Contains(m.Id))
            .Include(m => m.Listings).ThenInclude(l => l.LinkedModules)
            .Include(m => m.Listings).ThenInclude(l => l.IntegrationLinks).ThenInclude(il => il.Integration)
            .Include(m => m.LinkedUsers);

        var paged = await modsQuery.PagingAsync(query, x => x.DisplayId, ct);

        var reportsByMod = await CountRecentReportsAsync(unitOfRead, paged.Items, ct);

        var items = paged.Items.Select(m => new ModModel
        {
            Key = $"M-{m.DisplayId.Value}",
            ModId = m.Id,
            Name = m.Name.Value,
            Sources = m.Listings.Select(l => new ModSourceModel
            {
                Provider = l.ModProviderType,
                Id = l.ProviderModId.Value,
                Name = l.Name.Value,
                LinkType = l.LinkType,
            }).ToArray(),
            Modules = m.Listings.SelectMany(l => l.LinkedModules.Select(lm => (l.ModProviderType, Link: lm)))
                .GroupBy(x => x.Link.ModuleId)
                .Select(g => new ModModuleModel
                {
                    Id = g.Key.Value,
                    Prov = g.Any(x => x.Link.LinkType == ModToModuleLinkType.ByStaff) ? ModuleLinkProvenance.Manual : ModuleLinkProvenance.Auto,
                    Providers = g.Select(x => x.ModProviderType).Distinct().Order().ToArray(),
                }).ToArray(),
            SharedWith = m.LinkedUsers.Select(u => u.UserId)
                .Concat(m.Listings.SelectMany(l => l.IntegrationLinks).Select(il => il.Integration.UserId))
                .Where(u => u != userId)
                .Select(u => ((Guid) u).ToString())
                .Distinct()
                .ToArray(),
            Reports = reportsByMod.GetValueOrDefault(m.Id, 0),
        }).ToArray();

        return new Paging<ModModel>
        {
            Items = items,
            Metadata = paged.Metadata,
        };
    }

    private async Task<Dictionary<ModId, int>> CountRecentReportsAsync(IUnitOfRead unitOfRead, IReadOnlyList<ModEntity> mods, CancellationToken ct)
    {
        var modsByModuleId = new Dictionary<ModuleId, List<ModId>>();
        foreach (var mod in mods)
            foreach (var moduleId in mod.Listings.SelectMany(l => l.LinkedModules).Select(lm => lm.ModuleId).Distinct())
            {
                if (!modsByModuleId.TryGetValue(moduleId, out var list))
                    modsByModuleId[moduleId] = list = [];
                list.Add(mod.Id);
            }

        if (modsByModuleId.Count == 0)
            return [];

        var since = timeProvider.GetCurrentInstant().InUtc().Date.PlusDays(-30);
        var moduleIdStrings = modsByModuleId.Keys.Select(x => (string) x).ToList();

        var perModule = await unitOfRead.Query<StatisticsCrashReportsPerDayEntity>()
            .Where(x => x.Date >= since && moduleIdStrings.Contains((string) x.ModuleId))
            .GroupBy(x => x.ModuleId)
            .Select(g => new { ModuleId = g.Key, Count = g.Sum(x => x.Count) })
            .ToListAsync(ct);

        var reportsByMod = new Dictionary<ModId, int>();
        foreach (var row in perModule)
            foreach (var modId in modsByModuleId[row.ModuleId])
                reportsByMod[modId] = reportsByMod.GetValueOrDefault(modId) + row.Count;

        return reportsByMod;
    }
}