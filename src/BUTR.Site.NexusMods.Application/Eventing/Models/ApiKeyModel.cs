using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record ApiKeyModel
{
    public required ApiKeyId Id { get; init; }
    public required string Name { get; init; }
    public required string KeyPrefix { get; init; }
    public required Instant CreatedAt { get; init; }
    public Instant? LastUsedAt { get; init; }
    public Instant? RevokedAt { get; init; }
}