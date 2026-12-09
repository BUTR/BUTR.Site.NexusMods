using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record EventModel
{
    public required EventId Id { get; init; }
    public required string Type { get; init; }
    public required TenantId Tenant { get; init; }
    public required Instant OccurredAt { get; init; }
    public required JsonElement Data { get; init; }
}