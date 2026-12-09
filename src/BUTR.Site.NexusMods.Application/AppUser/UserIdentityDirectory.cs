using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser;

internal static class UserIdentityDirectory
{
    public sealed record Identity(IntegrationType Type, string ExternalId, string? Name);
    public sealed record Entry(AppUserId UserId, string DisplayName, List<Identity> Identities);

    public static ModProviderType ProviderFor(IntegrationType type) => type switch
    {
        IntegrationType.NexusMods => ModProviderType.NexusModsMod,
        IntegrationType.Steam => ModProviderType.SteamWorkshopItem,
        IntegrationType.GitHub => ModProviderType.GitHubRepository,
        _ => ModProviderType.None,
    };

    public static string DisplayNameFor(string? username, IReadOnlyList<Identity> identities, AppUserId userId) =>
        (string.IsNullOrWhiteSpace(username) ? null : username) ??
        identities.FirstOrDefault(x => x.Type == IntegrationType.NexusMods && x.Name is not null)?.Name ??
        identities.FirstOrDefault(x => x.Name is not null)?.Name ??
        identities.FirstOrDefault()?.ExternalId ??
        ((Guid) userId).ToString("N")[..8];

    public static async Task<Dictionary<AppUserId, Entry>> LoadAsync(IUnitOfRead unitOfRead, IReadOnlyCollection<AppUserId> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0)
            return [];

        var usernames = await unitOfRead.Query<AppUserEntity>()
            .Where(x => userIds.Contains(x.Id) && x.Username != null)
            .Select(x => new { x.Id, x.Username })
            .ToDictionaryAsync(x => x.Id, x => x.Username!, ct);

        var integrations = await unitOfRead.Query<IntegrationEntity>()
            .Where(x => userIds.Contains(x.UserId))
            .Select(x => new { x.UserId, x.IntegrationType, ExternalId = (string) x.IntegrationUserId })
            .ToListAsync(ct);

        var names = new Dictionary<(ModProviderType, string), string>();
        foreach (var group in integrations.GroupBy(x => ProviderFor(x.IntegrationType)))
        {
            if (group.Key == ModProviderType.None) continue;
            var externalIds = group.Select(x => ModProviderUserId.From(x.ExternalId)).Distinct().ToList();
            var rows = await unitOfRead.Query<ModProviderUserEntity>()
                .Where(x => x.ModProviderType == group.Key && externalIds.Contains(x.UserId) && x.Name != null)
                .Select(x => new { ExternalId = (string) x.UserId, x.Name })
                .ToListAsync(ct);
            foreach (var row in rows)
                names[(group.Key, row.ExternalId)] = row.Name!;
        }

        var result = new Dictionary<AppUserId, Entry>();
        foreach (var group in integrations.GroupBy(x => x.UserId))
        {
            var identities = group
                .Select(x => new Identity(x.IntegrationType, x.ExternalId, names.GetValueOrDefault((ProviderFor(x.IntegrationType), x.ExternalId))))
                .OrderBy(x => x.Type)
                .ToList();

            result[group.Key] = new Entry(group.Key, DisplayNameFor(usernames.GetValueOrDefault(group.Key), identities, group.Key), identities);
        }

        foreach (var userId in userIds.Where(x => !result.ContainsKey(x)))
            result[userId] = new Entry(userId, DisplayNameFor(usernames.GetValueOrDefault(userId), [], userId), []);

        return result;
    }
}