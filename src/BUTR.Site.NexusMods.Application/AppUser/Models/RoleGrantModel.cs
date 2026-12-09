using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record RoleGrantModel
{
    public required Guid UserId { get; init; }
    public required string UserName { get; init; }

    public required ApplicationRole Role { get; init; }

    public required IntegrationType GrantedVia { get; init; }

    public Guid? GrantedBy { get; init; }
    public string? GrantedByName { get; init; }
    public Instant? GrantedAt { get; init; }
}