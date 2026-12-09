using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

public sealed record ModuleIdToVersionModel
{
    public required ModuleId ModuleId { get; init; }
    public required ModuleVersion? Version { get; init; }
}