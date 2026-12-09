using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

public interface ICurrentUserService
{
    AppUserId UserId { get; }
    Guid TokenUid { get; }
    string Name { get; }
    string? AvatarUrl { get; }
    AuthenticationProviderType ProviderType { get; }

    Dictionary<string, string> Metadata { get; }

    Dictionary<TenantId, ApplicationRole> Roles { get; }

    bool IsSuperAdmin { get; }

    NexusModsUserId? NexusModsUserId { get; }
    string? GitHubUserId { get; }
    string? DiscordUserId { get; }
    SteamUserId? SteamUserId { get; }
    string? GOGUserId { get; }

    TenantModel[] AvailableTenants { get; }
    TenantModel[] OwnedTenants { get; }
}