using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetIntegrationDetachPreview;

internal sealed class GetIntegrationDetachPreviewQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetIntegrationDetachPreviewQuery, List<IntegrationDetachPreviewModel>?>
{
    public async ValueTask<Result<List<IntegrationDetachPreviewModel>?>> Handle(GetIntegrationDetachPreviewQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);

        var integration = await unitOfRead.Query<IntegrationEntity>()
            .FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == query.IntegrationType, ct);
        if (integration is null)
            return new List<IntegrationDetachPreviewModel>();

        var straddling = await ModDetach.StraddlingListingsAsync(
            unitOfRead.Query<IntegrationLinkedListingEntity>(),
            unitOfRead.Query<ModListingEntity>(),
            integration.IntegrationType, integration.IntegrationUserId, ct);
        if (straddling.Count == 0)
            return new List<IntegrationDetachPreviewModel>();

        var modIds = straddling.Select(x => x.ModId).Distinct().ToList();
        var modNames = (await unitOfRead.Query<ModEntity>()
                .Where(m => modIds.Contains(m.Id))
                .Select(m => new { m.Id, m.Name })
                .ToListAsync(ct))
            .ToDictionary(x => x.Id, x => x.Name);

        return straddling
            .Select(x => new IntegrationDetachPreviewModel
            {
                Provider = x.ProviderType,
                ProviderModId = x.ProviderModId.Value,
                ListingName = x.Name.Value,
                ModId = x.ModId.Value,
                ModName = modNames.TryGetValue(x.ModId, out var name) ? name.Value : string.Empty,
            })
            .ToList();
    }
}