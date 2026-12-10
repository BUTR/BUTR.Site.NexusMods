namespace BUTR.Site.NexusMods.Domain.Models.CrashReports;

public sealed record GenericSuggestedFix
{
    public GenericSuggestedFixType Type { get; init; }
}