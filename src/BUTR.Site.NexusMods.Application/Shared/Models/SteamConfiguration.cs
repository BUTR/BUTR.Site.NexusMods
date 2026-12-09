using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

internal class SteamConfiguration
{
    public required SteamUserId UserId { get; init; }
    public required string Name { get; init; }
    public required string? ProfileUrl { get; init; }
    public required Dictionary<string, string> Queries { get; init; }

    public static string ProfileUrlFor(SteamUserId userId) => $"https://steamcommunity.com/profiles/{userId.Value}";

    public static SteamConfiguration Create(SteamUserId userId, string name, Dictionary<string, string> queries) => new()
    {
        UserId = userId,
        Name = name,
        ProfileUrl = ProfileUrlFor(userId),
        Queries = queries,
    };
}
