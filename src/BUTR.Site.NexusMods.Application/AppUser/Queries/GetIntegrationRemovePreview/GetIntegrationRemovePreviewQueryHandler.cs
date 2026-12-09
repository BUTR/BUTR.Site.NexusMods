using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetIntegrationRemovePreview;

internal sealed class GetIntegrationRemovePreviewQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetIntegrationRemovePreviewQuery, IntegrationRemovePreviewModel?>
{
    public async ValueTask<Result<IntegrationRemovePreviewModel?>> Handle(GetIntegrationRemovePreviewQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        // TenantId.None so listings and role grants across every tenant are visible (mirrors the detach preview).
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);

        var integrations = await unitOfRead.Query<IntegrationEntity>()
            .Where(x => x.UserId == userId && x.IntegrationType == query.IntegrationType)
            .ToListAsync(ct);

        var empty = new IntegrationRemovePreviewModel { Listings = [], Roles = [] };
        if (integrations.Count == 0)
            return empty;

        // Every listing this integration currently owns that is grouped under a mod leaves the user's mods.
        var owned = new List<GroupedOwnedListing>();
        foreach (var integration in integrations)
        {
            owned.AddRange(await ModDisconnect.GroupedOwnedListingsAsync(
                unitOfRead.Query<IntegrationLinkedListingEntity>(),
                unitOfRead.Query<ModListingEntity>(),
                integration.IntegrationType, integration.IntegrationUserId, ct));
        }

        var modNames = new Dictionary<ModId, ModName>();
        if (owned.Count > 0)
        {
            var modIds = owned.Select(x => x.ModId).Distinct().ToList();
            modNames = (await unitOfRead.Query<ModEntity>()
                    .Where(m => modIds.Contains(m.Id))
                    .Select(m => new { m.Id, m.Name })
                    .ToListAsync(ct))
                .ToDictionary(x => x.Id, x => x.Name);
        }

        var listings = owned
            .Select(x => new IntegrationDetachPreviewModel
            {
                Provider = x.ProviderType,
                ProviderModId = x.ProviderModId.Value,
                ListingName = x.Name.Value,
                ModId = x.ModId.Value,
                ModName = modNames.TryGetValue(x.ModId, out var name) ? name.Value : string.Empty,
            })
            .ToList();

        // Role grants key on the login identity being removed, so they are permanently lost on disconnect.
        var identityIds = integrations.Select(x => x.IntegrationUserId).ToList();
        var grantRows = await unitOfRead.Query<AppUserRoleGrantEntity>()
            .Where(g => g.IntegrationType == query.IntegrationType && identityIds.Contains(g.IntegrationUserId))
            .Select(g => new { g.TenantId, g.Role })
            .ToListAsync(ct);
        var roles = grantRows
            .Select(x => new TenantRoleModel(x.TenantId, x.Role))
            .Distinct()
            .ToList();

        return new IntegrationRemovePreviewModel { Listings = listings, Roles = roles };
    }
}