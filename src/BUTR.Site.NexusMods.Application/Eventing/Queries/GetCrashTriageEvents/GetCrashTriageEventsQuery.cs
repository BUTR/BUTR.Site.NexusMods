using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetEventsSince;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetCrashTriageEvents;

/// <summary>
/// The event feed for automatic crash triage: like <see cref="GetEventsSinceQuery"/>, but an unknown cursor is an error,
/// it can start from a point in time, and crash report events carry the report's current state and the caller's status.
/// </summary>
public sealed record GetCrashTriageEventsQuery(
    EventId? Since = null,
    Instant? SinceTime = null,
    int Limit = GetEventsSinceQuery.DefaultLimit,
    string? ModuleId = null) : IAppQuery<CrashTriageEventsPageModel>
{
    /// <summary>An event written this long after its report was uploaded came from a re-ingest or recompute.</summary>
    public static readonly Duration BackfillThreshold = Duration.FromHours(24);
}
