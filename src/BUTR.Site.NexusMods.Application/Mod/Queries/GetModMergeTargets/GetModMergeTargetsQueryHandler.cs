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

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModMergeTargets;

internal sealed class GetModMergeTargetsQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetModMergeTargetsQuery, List<ModMergeTargetModel>?>
{
    public async ValueTask<Result<List<ModMergeTargetModel>?>> Handle(GetModMergeTargetsQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;
        var excludeId = query.ModId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var ownedModIds = unitOfRead.Query<AppUserLinkedModEntity>()
            .Where(x => x.UserId == userId && x.LinkType == AppUserToModLinkType.ByAPIConfirmation)
            .Select(x => x.ModId)
            .Union(UserModAccess.OwnedListings(unitOfRead, userId)
                .Where(l => l.ModId != null)
                .Select(l => l.ModId!.Value));

        var blockingProviders = (await unitOfRead.Query<ModListingEntity>()
                .Where(l => l.ModId == excludeId)
                .Select(l => l.ModProviderType)
                .Distinct()
                .ToListAsync(ct))
            .Where(p => !p.AllowsMultiplePerMod())
            .ToHashSet();

        var rows = await unitOfRead.Query<ModEntity>()
            .Where(m => ownedModIds.Contains(m.Id) && m.Id != excludeId)
            .Include(m => m.Listings)
            .ToListAsync(ct);

        return rows
            .Where(r => !r.Listings.Any(l => blockingProviders.Contains(l.ModProviderType)))
            .Select(r => new ModMergeTargetModel
            {
                Key = $"M-{r.DisplayId.Value}",
                ModId = r.Id,
                Name = r.Name.Value,
                Providers = r.Listings.Select(l => l.ModProviderType.ToString()).Distinct().ToArray(),
            })
            .ToList();
    }
}