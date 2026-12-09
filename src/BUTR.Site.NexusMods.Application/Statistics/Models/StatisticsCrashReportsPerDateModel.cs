using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public sealed record StatisticsCrashReportsPerDateModel
{
    public required LocalDate Date { get; init; }
    public required GameVersion GameVersion { get; init; }
    public required ModProviderModId ModId { get; init; }
    public required ModuleId ModuleId { get; init; }
    public required ModuleVersion ModuleVersion { get; init; }
    public required int Count { get; init; }
}