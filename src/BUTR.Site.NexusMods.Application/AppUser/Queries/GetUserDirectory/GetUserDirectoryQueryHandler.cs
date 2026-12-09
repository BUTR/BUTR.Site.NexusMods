using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetUserDirectory;

internal sealed class GetUserDirectoryQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetUserDirectoryQuery, List<DirectoryUserModel>?>
{
    private const int MaxResults = 20;

    public async ValueTask<Result<List<DirectoryUserModel>?>> Handle(GetUserDirectoryQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var search = query.Search.Trim();
        if (search.Length < 2)
            return new List<DirectoryUserModel>();

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var matched = new List<AppUserId>();

        if (Guid.TryParse(search, out var guid))
        {
            var siteId = AppUserId.From(guid);
            if (await unitOfRead.Query<AppUserEntity>().AnyAsync(x => x.Id == siteId, ct))
                matched.Add(siteId);
        }

        var pattern = search.ToLowerInvariant();

        matched.AddRange(await unitOfRead.Query<AppUserEntity>()
            .Where(x => x.Username != null && x.Username!.ToLower().Contains(pattern))
            .Where(x => query.Scope == IntegrationType.None || x.Integrations.Any(i => i.IntegrationType == query.Scope))
            .Select(x => x.Id)
            .Take(MaxResults)
            .ToListAsync(ct));

        matched.AddRange(await unitOfRead.Query<IntegrationEntity>()
            .Select(x => new { x.UserId, x.IntegrationType, ExternalId = (string) x.IntegrationUserId })
            .Where(x => (query.Scope == IntegrationType.None || x.IntegrationType == query.Scope) && x.ExternalId.ToLower().Contains(pattern))
            .Select(x => x.UserId)
            .Distinct()
            .Take(MaxResults)
            .ToListAsync(ct));

        var providers = query.Scope == IntegrationType.None
            ? new[] { IntegrationType.NexusMods, IntegrationType.Steam, IntegrationType.GitHub }
            : [query.Scope];
        foreach (var integrationType in providers)
        {
            var provider = UserIdentityDirectory.ProviderFor(integrationType);
            if (provider == ModProviderType.None) continue;

            var externalIds = await unitOfRead.Query<ModProviderUserEntity>()
                .Where(x => x.ModProviderType == provider && x.Name != null && x.Name!.ToLower().Contains(pattern))
                .Select(x => (string) x.UserId)
                .Take(MaxResults)
                .ToListAsync(ct);
            if (externalIds.Count == 0) continue;

            var typedIds = externalIds.Select(IntegrationUserId.From).ToList();
            matched.AddRange(await unitOfRead.Query<IntegrationEntity>()
                .Where(x => x.IntegrationType == integrationType && typedIds.Contains(x.IntegrationUserId))
                .Select(x => x.UserId)
                .ToListAsync(ct));
        }

        var userIds = matched.Distinct().Take(MaxResults).ToList();
        var entries = await UserIdentityDirectory.LoadAsync(unitOfRead, userIds, ct);

        var roles = await EffectiveRoleQueries.EffectiveRolesByUserAsync(
            unitOfRead.Query<AppUserRoleGrantEntity>(),
            unitOfRead.Query<IntegrationEntity>(),
            tenant, userIds, ct);

        return userIds
            .Select(id => entries[id])
            .Select(e => new DirectoryUserModel
            {
                UserId = (Guid) e.UserId,
                Name = e.DisplayName,
                Identities = e.Identities.Select(i => new DirectoryIdentityModel { Type = i.Type, ExternalId = i.ExternalId, Name = i.Name }).ToArray(),
                Role = roles.GetValueOrDefault(e.UserId, ApplicationRole.User),
            }).ToList();
    }
}