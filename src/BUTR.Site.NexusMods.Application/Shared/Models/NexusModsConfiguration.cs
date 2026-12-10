using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

public class NexusModsConfiguration
{
    public required NexusModsUserId UserId { get; init; }
    public required NexusModsUserName Name { get; init; }
    public required NexusModsUserEMail? EMail { get; init; }
    public required string? ProfileUrl { get; init; }
    public required bool IsSupporter { get; init; }
    public required bool IsPremium { get; init; }
    public required NexusModsAuthenticationType AuthenticationType { get; init; }
    public required NexusModsApiKey? APIKey { get; init; }
    public required string? AccessToken { get; init; }
    public required string? RefreshToken { get; init; }

    public static NexusModsConfiguration FromApiKey(NexusModsValidateResponse validated) => new()
    {
        UserId = validated.UserId,
        Name = validated.Name,
        EMail = validated.EMail,
        ProfileUrl = validated.ProfileUrl,
        IsSupporter = validated.IsSupporter,
        IsPremium = validated.IsPremium,
        AuthenticationType = NexusModsAuthenticationType.ApiKey,
        APIKey = validated.Key,
        AccessToken = null,
        RefreshToken = null,
    };

    public static NexusModsConfiguration FromOAuth(NexusModsUserInfo userInfo, string? accessToken, string? refreshToken) => new()
    {
        UserId = userInfo.UserId,
        Name = userInfo.Name,
        EMail = userInfo.EMail,
        ProfileUrl = null,
        IsSupporter = userInfo.MembershipRoles.Contains("supporter", StringComparer.OrdinalIgnoreCase),
        IsPremium = userInfo.MembershipRoles.Any(x => x.Contains("premium", StringComparison.OrdinalIgnoreCase)),
        AuthenticationType = NexusModsAuthenticationType.OAuth2,
        APIKey = null,
        AccessToken = accessToken,
        RefreshToken = refreshToken,
    };

    public NexusModsConfiguration WithRefreshedTokens(string? accessToken, string? refreshToken) => new()
    {
        UserId = UserId,
        Name = Name,
        EMail = EMail,
        ProfileUrl = ProfileUrl,
        IsSupporter = IsSupporter,
        IsPremium = IsPremium,
        AuthenticationType = AuthenticationType,
        APIKey = APIKey,
        AccessToken = accessToken,
        RefreshToken = refreshToken,
    };
}