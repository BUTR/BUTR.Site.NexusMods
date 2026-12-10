using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser;

internal static class EffectiveRoleQueries
{
    // A grant is attached to a login identity; an account's effective role is the highest role over the identities
    // it owns. These helpers join grants to their owning integration so the role reflects current ownership.
    private static IQueryable<OwnedGrant> OwnedGrants(IQueryable<AppUserRoleGrantEntity> grants, IQueryable<IntegrationEntity> integrations) =>
        from g in grants
        join i in integrations on new { g.IntegrationType, g.IntegrationUserId } equals new { i.IntegrationType, i.IntegrationUserId }
        select new OwnedGrant { UserId = i.UserId, TenantId = g.TenantId, Role = g.Role };

    public static async Task<Dictionary<TenantId, ApplicationRole>> EffectiveRolesByTenantAsync(
        IQueryable<AppUserRoleGrantEntity> grants,
        IQueryable<IntegrationEntity> integrations,
        AppUserId userId,
        CancellationToken ct) =>
        (await OwnedGrants(grants, integrations)
            .Where(x => x.UserId == userId)
            .GroupBy(x => x.TenantId)
            .Select(g => new
            {
                g.Key,
                Rank = g.Max(x =>
                    x.Role == ApplicationRole.SuperAdministrator ? 4
                    : x.Role == ApplicationRole.Administrator ? 3
                    : x.Role == ApplicationRole.Moderator ? 2
                    : x.Role == ApplicationRole.User ? 1
                    : 0),
            })
            .ToListAsync(ct))
        .ToDictionary(x => x.Key, x => ApplicationRole.FromPrecedence(x.Rank));

    public static async Task<Dictionary<AppUserId, ApplicationRole>> EffectiveRolesByUserAsync(
        IQueryable<AppUserRoleGrantEntity> grants,
        IQueryable<IntegrationEntity> integrations,
        TenantId tenant,
        IReadOnlyCollection<AppUserId> userIds,
        CancellationToken ct) =>
        (await OwnedGrants(grants, integrations)
            .Where(x => x.TenantId == tenant && userIds.Contains(x.UserId))
            .GroupBy(x => x.UserId)
            .Select(g => new
            {
                g.Key,
                Rank = g.Max(x =>
                    x.Role == ApplicationRole.SuperAdministrator ? 4
                    : x.Role == ApplicationRole.Administrator ? 3
                    : x.Role == ApplicationRole.Moderator ? 2
                    : x.Role == ApplicationRole.User ? 1
                    : 0),
            })
            .ToListAsync(ct))
        .ToDictionary(x => x.Key, x => ApplicationRole.FromPrecedence(x.Rank));

    private sealed class OwnedGrant
    {
        public required AppUserId UserId { get; init; }
        public required TenantId TenantId { get; init; }
        public required ApplicationRole Role { get; init; }
    }
}