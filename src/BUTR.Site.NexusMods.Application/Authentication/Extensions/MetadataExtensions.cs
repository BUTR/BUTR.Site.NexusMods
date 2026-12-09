using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.Authentication.Extensions;

public static class MetadataExtensions
{
    public const string MetadataVersionKey = "MetadataVersion";
    public const string TokenGenerationKey = "TokenGeneration";

    extension(Dictionary<string, string> metadata)
    {
        public UserTypedMetadata GetTypedMetadata()
        {
            if (!metadata.TryGetValue(nameof(UserTypedMetadata), out var typedMetadataRaw)) return new();
            return JsonSerializer.Deserialize<UserTypedMetadata>(typedMetadataRaw, SerializerContext.Default.UserTypedMetadata) ?? new();
        }

        public int GetMetadataVersion() =>
            metadata.TryGetValue(MetadataVersionKey, out var raw) && int.TryParse(raw, out var version) ? version : 0;

        public int GetTokenGeneration() =>
            metadata.TryGetValue(TokenGenerationKey, out var raw) && int.TryParse(raw, out var generation) ? generation : 0;

        public NexusModsUserId? GetNexusModsUserId() => metadata.GetTypedMetadata().ConnectedIntegrations
            .FirstOrDefault(x => x.Type == IntegrationType.NexusMods)?.Id is { } id ? NexusModsUserId.Parse(id) : null;

        public string? GetGitHubId() => metadata.GetTypedMetadata().ConnectedIntegrations
            .FirstOrDefault(x => x.Type == IntegrationType.GitHub)?.Id;

        public string? GetDiscordId() => metadata.GetTypedMetadata().ConnectedIntegrations
            .FirstOrDefault(x => x.Type == IntegrationType.Discord)?.Id;

        public string? GetGOGId() => metadata.GetTypedMetadata().ConnectedIntegrations
            .FirstOrDefault(x => x.Type == IntegrationType.GOG)?.Id;

        public SteamUserId? GetSteamId() => metadata.GetTypedMetadata().ConnectedIntegrations
            .FirstOrDefault(x => x.Type == IntegrationType.Steam)?.Id is { } id ? SteamUserId.From(id) : null;

        public string? GetUsername() => metadata.GetTypedMetadata().Username;

        public string? GetEmail() => metadata.GetTypedMetadata().Email;

        public bool GetEmailConfirmed() => metadata.GetTypedMetadata().EmailConfirmed;

        public Dictionary<TenantId, ApplicationRole> GetRoles() => metadata.GetTypedMetadata().Roles;

        public bool IsSuperAdmin() => metadata.GetRoles().IsSuperAdmin();

        public TenantModel[] GetOwnedTenants() => metadata.GetTypedMetadata().ConnectedIntegrations
            .SelectMany(x => x.Owned).Select(x => new TenantModel
            {
                TenantId = x,
                Name = x.ToName(),
            }).ToArray();

        public TenantModel[] GetAvailableTenants()
        {
            var roles = metadata.GetRoles();
            var isSuperAdmin = roles.IsSuperAdmin();
            return TenantId.Values
                .Where(x => isSuperAdmin || x.IsPublic() || roles.GetValueOrDefault(x, ApplicationRole.User).IsStaff())
                .Select(x => new TenantModel
                {
                    TenantId = x,
                    Name = x.ToName(),
                }).ToArray();
        }
    }

    extension(Dictionary<TenantId, ApplicationRole> roles)
    {
        public bool IsSuperAdmin() =>
            roles.GetValueOrDefault(TenantId.None, ApplicationRole.Anonymous) == ApplicationRole.SuperAdministrator;
    }
}