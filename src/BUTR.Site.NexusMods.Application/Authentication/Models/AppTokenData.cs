using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Authentication.Models;

public sealed record AppTokenData
{
    public required AppUserId UserId { get; init; }
    public required string Name { get; init; }
    public required string? AvatarUrl { get; init; }
    public required AuthenticationProviderType? ProviderType { get; init; }

    public required Dictionary<string, string> Metadata { get; init; }

    public required Guid TokenUid { get; init; }
}