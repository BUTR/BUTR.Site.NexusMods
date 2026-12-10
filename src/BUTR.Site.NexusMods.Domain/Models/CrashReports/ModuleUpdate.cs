using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Models.CrashReports;

public sealed record ModuleUpdate
{
    public required ModuleId ModuleId { get; init; }
    public required ModuleVersion ModuleVersion { get; init; }
    public required bool IsModuleInvolved { get; init; }
}