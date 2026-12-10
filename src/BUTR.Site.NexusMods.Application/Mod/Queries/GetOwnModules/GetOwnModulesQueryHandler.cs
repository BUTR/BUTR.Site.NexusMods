using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetOwnModules;

internal sealed class GetOwnModulesQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetOwnModulesQuery, OwnModulesModel>
{
    internal sealed record ListingRow(ModProviderType Provider, string ModId, string Name);

    internal sealed record LinkRow(ModProviderType Provider, string ModId, string ModuleId);

    public async ValueTask<Result<OwnModulesModel?>> Handle(GetOwnModulesQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        // The same listings and modules UserModAccess.LoadCrashReportVisibilityAsync grants visibility through.
        var listings = await UserModAccess.UserListings(unitOfRead, userId)
            .Select(l => new ListingRow(l.ModProviderType, (string) l.ProviderModId, (string) l.Name))
            .ToListAsync(ct);
        var links = await UserModAccess.UserListings(unitOfRead, userId)
            .SelectMany(l => l.LinkedModules)
            .Select(m => new LinkRow(m.ModProviderType, (string) m.ModId, (string) m.ModuleId))
            .ToListAsync(ct);
        var direct = await unitOfRead.Query<AppUserLinkedModuleEntity>()
            .Where(x => x.UserId == userId)
            .Select(x => (string) x.ModuleId)
            .ToListAsync(ct);

        return Compose(tenant, listings, links, direct);
    }

    internal static OwnModulesModel Compose(TenantId tenant, IReadOnlyList<ListingRow> listings, IReadOnlyList<LinkRow> links, IReadOnlyList<string> direct)
    {
        var modulesByListing = links
            .GroupBy(x => (x.Provider, x.ModId))
            .ToDictionary(g => g.Key, g => g.Select(x => x.ModuleId).Distinct().Order(StringComparer.Ordinal).ToArray());

        var mods = listings
            .DistinctBy(x => (x.Provider, x.ModId))
            .OrderBy(x => x.Provider).ThenBy(x => x.ModId, StringComparer.Ordinal)
            .Select(x =>
            {
                var name = string.IsNullOrEmpty(x.Name) ? null : x.Name;
                return new OwnModModel
                {
                    Provider = x.Provider,
                    ModId = x.ModId,
                    Name = name,
                    Url = ModPageUrl.Of(tenant, x.Provider, x.ModId, name),
                    ModuleIds = modulesByListing.GetValueOrDefault((x.Provider, x.ModId), []),
                };
            })
            .ToArray();

        var directModuleIds = direct.Distinct().Order(StringComparer.Ordinal).ToArray();
        return new OwnModulesModel
        {
            Mods = mods,
            DirectModuleIds = directModuleIds,
            ModuleIds = mods.SelectMany(x => x.ModuleIds).Concat(directModuleIds).Distinct().Order(StringComparer.Ordinal).ToArray(),
        };
    }
}
