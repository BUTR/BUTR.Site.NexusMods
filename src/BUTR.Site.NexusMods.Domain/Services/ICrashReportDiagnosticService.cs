using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;
using BUTR.Site.NexusMods.Domain.Models.CrashReports;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Services;

public interface ICrashReportDiagnosticService
{
    IAsyncEnumerable<ModuleSuggestedFix> GetModuleSuggestionsAsync(CrashReportId crashReportId, CancellationToken ct);
    IEnumerable<ModuleSuggestedFix> GetModuleSuggestions(CrashReportEntity crashReport);
    IAsyncEnumerable<ModuleUpdate> GetModuleUpdatesAsync(CrashReportId crashReportId, CancellationToken ct);
    Task<CompatibilityScoreModel?> GetCompatibilityScoreAsync(CompatibilityScoreRequest crashReport, CancellationToken ct);
}