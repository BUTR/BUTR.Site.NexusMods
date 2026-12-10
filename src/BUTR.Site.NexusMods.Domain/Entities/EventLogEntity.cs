using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class EventLogEntity : ITenantEntity
{
    public static EventLogEntity Create(TenantId tenant, string type, string payload, string[] moduleIds, string[] modPairs, Instant now) => new()
    {
        TenantId = tenant,
        EventId = EventId.From(Guid.CreateVersion7()),
        Type = type,
        Payload = payload,
        ModuleIds = moduleIds,
        ModPairs = modPairs,
        OccurredAt = now,
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required EventId EventId { get; init; }

    public required string Type { get; init; }
    public required string Payload { get; init; }
    public required string[] ModuleIds { get; init; }
    public required string[] ModPairs { get; init; }
    public required Instant OccurredAt { get; init; }
}