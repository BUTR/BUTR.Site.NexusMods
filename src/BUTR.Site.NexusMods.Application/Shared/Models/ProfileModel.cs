using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

public sealed record ProfileModel
{
    public required Guid UserId { get; init; }
    public required string Name { get; init; }
    public required string? AvatarUrl { get; init; }
    public required AuthenticationProviderType ProviderType { get; init; }

    public required string? Email { get; init; }
    public required bool EmailConfirmed { get; init; }

    public required TenantRoleModel[] Roles { get; init; }

    public required bool IsSuperAdmin { get; init; }

    public required int? NexusModsUserId { get; init; }
    public required string? GitHubUserId { get; init; }
    public required string? DiscordUserId { get; init; }
    public required string? SteamUserId { get; init; }
    public required string? GOGUserId { get; init; }

    public required TenantModel[] OwnedTenants { get; init; }

    public required TenantModel[] AvailableTenants { get; init; }
}