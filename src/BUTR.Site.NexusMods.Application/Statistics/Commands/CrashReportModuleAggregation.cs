using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Commands;

public sealed record CrashReportModuleCount(
    GameVersion GameVersion,
    ModProviderType ModProviderType,
    ModProviderModId ModId,
    ModuleId ModuleId,
    ModuleVersion ModuleVersion,
    int Count);

internal static class CrashReportModuleAggregation
{
    public static async Task<List<CrashReportModuleCount>> CountInvolvedModulesAsync(IUnitOfWrite unitOfWrite, Instant start, Instant end, CancellationToken ct) =>
        await unitOfWrite.Query<CrashReportEntity>()
            .Where(x => x.CreatedAt >= start && x.CreatedAt < end)
            .SelectMany(x => x.Modules.Where(y => y.InvolvedIndex != null).Select(y => new
            {
                x.GameVersion,
                y.ModProviderType,
                y.ModId,
                y.ModuleId,
                Version = y.ModuleVersion,
            }))
            .GroupBy(x => new
            {
                x.GameVersion,
                x.ModProviderType,
                x.ModId,
                x.ModuleId,
                x.Version,
            })
            .Select(x => new CrashReportModuleCount(
                x.Key.GameVersion,
                x.Key.ModProviderType ?? ModProviderType.None,
                x.Key.ModId ?? ModProviderModId.None,
                x.Key.ModuleId,
                x.Key.Version,
                x.Count()))
            .ToListAsync(ct);
}