using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Entities.Json;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class QuartzExecutionLogEntity : IEntity
{
    public TenantId TenantId { get; init; }

    // Null until stored: the upsert writes a column's default SQL only for a null value, so a 0 here would be inserted as is.
    public int? LogId { get; init; }

    [IsIdentity]
    public required string RunInstanceId { get; init; }
    [IsIdentity]
    public required string JobName { get; init; }
    [IsIdentity]
    public required string JobGroup { get; init; }
    [IsIdentity]
    public required string TriggerName { get; init; }
    [IsIdentity]
    public required string TriggerGroup { get; init; }
    [IsIdentity]
    public required Instant FireTimeUtc { get; init; }
    public required Duration JobRunTime { get; init; }

    public required Instant? ScheduleFireTimeUtc { get; init; }

    public required int RetryCount { get; init; }

    public required bool? IsSuccess { get; init; }
    public required bool? IsException { get; init; }
    public required bool? IsVetoed { get; set; }

    public required string? ErrorMessage { get; init; }
    public QuartzExecutionLogDetailModel? ExecutionLogDetail { get; init; }
    public required string? Result { get; init; }
    public required string? ReturnCode { get; init; }

    // Null until stored, like LogId: the database fills in now().
    public Instant? DateAddedUtc { get; init; }
    public string? MachineName { get; init; } = Environment.MachineName;

    public Instant? GetFinishTimeUtc() => FireTimeUtc.Plus(JobRunTime);
}