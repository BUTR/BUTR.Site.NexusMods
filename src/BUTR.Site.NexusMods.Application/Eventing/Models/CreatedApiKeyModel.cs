using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record CreatedApiKeyModel
{
    public required ApiKeyId Id { get; init; }
    public required string Name { get; init; }
    public required string Key { get; init; }
    public required Instant CreatedAt { get; init; }
}