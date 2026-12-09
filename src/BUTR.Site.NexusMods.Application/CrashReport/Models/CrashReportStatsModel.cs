namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

public sealed record CrashReportStatsModel
{
    public required int NewThisWeek { get; init; }
    public required int AwaitingTriage { get; init; }
    public required int Fixed30d { get; init; }
}