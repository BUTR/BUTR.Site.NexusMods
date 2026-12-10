using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record DirectoryIdentityModel
{
    public required IntegrationType Type { get; init; }

    public required string ExternalId { get; init; }

    public string? Name { get; init; }
}

public sealed record DirectoryUserModel
{
    public required Guid UserId { get; init; }

    public required string Name { get; init; }

    public required DirectoryIdentityModel[] Identities { get; init; }

    public required ApplicationRole Role { get; init; }
}