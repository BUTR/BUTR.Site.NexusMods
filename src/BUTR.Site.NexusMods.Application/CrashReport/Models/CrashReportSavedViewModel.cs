using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

public sealed record CrashReportSavedViewModel
{
    public required CrashReportSavedViewId ViewId { get; init; }
    public required string Name { get; init; }
    public required string Payload { get; init; }
    public required Instant CreatedAt { get; init; }
    public required Instant UpdatedAt { get; init; }
}