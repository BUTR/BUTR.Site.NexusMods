using BUTR.Site.NexusMods.Domain.Models.CrashReports;

namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

public sealed record CrashReportDiagnosticsModel
{
    public required ICollection<GenericSuggestedFix> Suggestions { get; init; }
    public required ICollection<ModuleSuggestedFix> ModuleSuggestions { get; init; }
    public required ICollection<ModuleUpdate> ModuleUpdates { get; init; }
}