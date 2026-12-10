using BUTR.Site.NexusMods.Domain.Enums;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record UserIntegrationModel
{
    public required IntegrationType Type { get; init; }

    public required string ExternalId { get; init; }

    public string? Name { get; init; }

    public string? ProfileUrl { get; init; }

    public Instant? InvalidatedAt { get; init; }
}