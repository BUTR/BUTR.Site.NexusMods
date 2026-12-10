using BUTR.Site.NexusMods.Application.Authentication.Extensions;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Models;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.AspNetCore.Http;

using System;
using System.Collections.Generic;
using System.Linq;

namespace BUTR.Site.NexusMods.Server.Services;

[ScopedService<ICurrentUserService>]
internal class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        LazyMetadata = new Lazy<Dictionary<string, string>>(() => HttpContext.GetMetadata());
        _httpContextAccessor = httpContextAccessor;
    }

    private HttpContext HttpContext => _httpContextAccessor.HttpContext ?? throw new InvalidOperationException("No HttpContext available");
    private Lazy<Dictionary<string, string>> LazyMetadata { get; }

    public AppUserId UserId => HttpContext.GetUserId();
    public Guid TokenUid => HttpContext.GetTokenUid();
    public string Name => HttpContext.GetName();
    public string? AvatarUrl => HttpContext.GetAvatarUrl();
    public AuthenticationProviderType ProviderType => HttpContext.GetAuthenticationProvider();
    public Dictionary<string, string> Metadata => LazyMetadata.Value;

    public Dictionary<TenantId, ApplicationRole> Roles => IsSuperAdmin
        ? TenantId.Values.ToDictionary(t => t, _ => ApplicationRole.Administrator)
        : Metadata.GetRoles();

    public bool IsSuperAdmin => Metadata.IsSuperAdmin();

    public NexusModsUserId? NexusModsUserId => Metadata.GetNexusModsUserId();
    public string? GitHubUserId => Metadata.GetGitHubId();
    public string? DiscordUserId => Metadata.GetDiscordId();
    public SteamUserId? SteamUserId => Metadata.GetSteamId();
    public string? GOGUserId => Metadata.GetGOGId();

    public TenantModel[] AvailableTenants => Metadata.GetAvailableTenants();
    public TenantModel[] OwnedTenants => Metadata.GetOwnedTenants();
}