using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// The log a finished Quartz run wrote, as gzipped JSON lines. Keyed like its <see cref="QuartzExecutionLogEntity"/>:
/// the run instance id restarts with the scheduler, the fire time does not.
/// </summary>
public sealed partial class QuartzExecutionOutputEntity : IEntity
{
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required string RunInstanceId { get; init; }
    [IsIdentity]
    public required Instant FireTimeUtc { get; init; }

    public required int LineCount { get; init; }
    public required bool IsTruncated { get; init; }
    public required byte[] Content { get; init; }

    // Null until stored: the upsert writes a column's default SQL only for a null value.
    public Instant? DateAddedUtc { get; init; }
}
