using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Models.CrashReports;

public sealed record ModuleSuggestedFix
{
    public required ModuleId ModuleId { get; init; }
    public required ModuleSuggestedFixType Type { get; init; }
}