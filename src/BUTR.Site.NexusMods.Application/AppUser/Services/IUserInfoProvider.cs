using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

public interface IUserInfoProvider
{
    Task<Result<Dictionary<string, string>?>> GetUserInfo(AppUserId userId, CancellationToken ct);

    Task<Result<AppUserProfileData?>> GetProfileData(AppUserId userId, CancellationToken ct);

    ProfileModel GenerateProfile(AppUserInfo userInfo);

    Task<Result<TokenResponse?>> IssueTokenResponseAsync(AppUserId userId, string name, string? avatarUrl, AuthenticationProviderType providerType, CancellationToken ct);
}