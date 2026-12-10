using BUTR.Site.NexusMods.Application.Authentication.Extensions;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using System.Globalization;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

[ScopedService<IUserInfoProvider>]
public class UserInfoProvider(
    IUnitOfWorkFactory unitOfWorkFactory,
    ITokenGenerator tokenGenerator) : IUserInfoProvider
{
    public async Task<Result<Dictionary<string, string>?>> GetUserInfo(AppUserId userId, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var user = await unitOfRead.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .Where(x => x.Id == userId)
            .Select(x => new
            {
                x.Username,
                x.Email,
                x.EmailConfirmed,

                Connected = x.Integrations
                    .Select(y => new { y.IntegrationType, IntegrationId = y.IntegrationUserId })
                    .ToArray(),

                Owned = x.Integrations
                    .SelectMany(y => y.OwnedTenants)
                    .Select(y => new { y.IntegrationType, y.TenantId })
                    .ToArray(),

                x.IsSuperAdmin,

                x.MetadataVersion,
                x.TokenGeneration,
            }).FirstOrDefaultAsync(ct);

        if (user is null)
            return new NotFoundException("User not found");

        var roles = await EffectiveRoleQueries.EffectiveRolesByTenantAsync(
            unitOfRead.Query<AppUserRoleGrantEntity>().IgnoreQueryFilters(),
            unitOfRead.Query<IntegrationEntity>().IgnoreQueryFilters(),
            userId, ct);
        if (user.IsSuperAdmin)
            roles[TenantId.None] = ApplicationRole.SuperAdministrator;

        var typedMetadata = new UserTypedMetadata
        {
            Roles = roles,
            ConnectedIntegrations = (from type in user.Connected.Select(c => c.IntegrationType).Union(user.Owned.Select(o => o.IntegrationType))
                                     join c in user.Connected on type equals c.IntegrationType into cg
                                     join o in user.Owned on type equals o.IntegrationType into og
                                     select new ConnectedIntegration
                                     {
                                         Type = type,
                                         Id = (string?) cg.Select(x => x.IntegrationId).FirstOrDefault(),
                                         Owned = og.Select(x => x.TenantId).ToArray(),
                                     }).ToArray(),
            // Names stored before the length rule existed must not push the token past the header size limit.
            Username = user.Username is null ? null : UsernameRules.Truncate(user.Username),
            Email = user.Email,
            EmailConfirmed = user.EmailConfirmed,
        };
        var metadata = new Dictionary<string, string>
        {
            { nameof(UserTypedMetadata), JsonSerializer.Serialize(typedMetadata, SerializerContext.Default.UserTypedMetadata) },
            { MetadataExtensions.MetadataVersionKey, user.MetadataVersion.ToString(CultureInfo.InvariantCulture) },
            { MetadataExtensions.TokenGenerationKey, user.TokenGeneration.ToString(CultureInfo.InvariantCulture) },
        };
        return metadata;
    }

    public async Task<Result<AppUserProfileData?>> GetProfileData(AppUserId userId, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var data = await unitOfRead.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .Where(x => x.Id == userId)
            .Select(x => new AppUserProfileData
            {
                Username = x.Username,
                Email = x.Email,
                EmailConfirmed = x.EmailConfirmed,
            })
            .FirstOrDefaultAsync(ct);

        if (data is null)
            return new NotFoundException("User not found");

        return data;
    }

    public ProfileModel GenerateProfile(AppUserInfo userInfo) => new()
    {
        UserId = userInfo.UserId.Value,
        Name = userInfo.Metadata.GetUsername() ?? userInfo.Name,
        AvatarUrl = userInfo.AvatarUrl,
        ProviderType = userInfo.ProviderType,
        Email = userInfo.Metadata.GetEmail(),
        EmailConfirmed = userInfo.Metadata.GetEmailConfirmed(),
        Roles = userInfo.Metadata.GetRoles()
            .Where(x => x.Key != TenantId.None)
            .Select(x => new TenantRoleModel(x.Key, x.Value))
            .ToArray(),
        IsSuperAdmin = userInfo.Metadata.IsSuperAdmin(),
        NexusModsUserId = userInfo.Metadata.GetNexusModsUserId()?.Value,
        GitHubUserId = userInfo.Metadata.GetGitHubId(),
        DiscordUserId = userInfo.Metadata.GetDiscordId(),
        GOGUserId = userInfo.Metadata.GetGOGId(),
        SteamUserId = userInfo.Metadata.GetSteamId()?.Value,
        OwnedTenants = userInfo.Metadata.GetOwnedTenants(),
        AvailableTenants = userInfo.Metadata.GetAvailableTenants(),
    };

    public async Task<Result<TokenResponse?>> IssueTokenResponseAsync(AppUserId userId, string name, string? avatarUrl, AuthenticationProviderType providerType, CancellationToken ct)
    {
        var metadataResult = await GetUserInfo(userId, ct);
        if (metadataResult.IsFailure)
            return metadataResult.Error;

        var appUserInfo = new AppUserInfo
        {
            UserId = userId,
            Name = name,
            AvatarUrl = avatarUrl,
            ProviderType = providerType,
            Metadata = metadataResult.Value,
        };

        var generatedToken = await tokenGenerator.GenerateTokenAsync(appUserInfo);

        var profile = GenerateProfile(appUserInfo);

        return new TokenResponse(generatedToken.Token, profile);
    }
}