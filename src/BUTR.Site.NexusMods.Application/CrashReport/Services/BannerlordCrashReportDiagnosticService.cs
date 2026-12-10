using Bannerlord.ModuleManager;

using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Entities.Json;
using BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;
using BUTR.Site.NexusMods.Domain.Models.CrashReports;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Application.CrashReport.Services;

public class BannerlordCrashReportDiagnosticService : ICrashReportDiagnosticService
{
    private readonly IUnitOfWorkFactory _unitOfWorkFactory;

    public BannerlordCrashReportDiagnosticService(IUnitOfWorkFactory unitOfWorkFactory)
    {
        _unitOfWorkFactory = unitOfWorkFactory;
    }

    private static bool IsABIException(CrashReportToExceptionTypeEntity? exception)
    {
        if (exception is null) return false;

        if (exception.ExceptionTypeId == "System.TypeLoadException") return true;

        if (exception.ExceptionTypeId == "System.MissingFieldException") return true;

        if (exception.ExceptionTypeId == "System.MissingMemberException") return true;

        if (exception.ExceptionTypeId == "System.MissingMethodException") return true;

        return false;
    }

    public IEnumerable<ModuleSuggestedFix> GetModuleSuggestions(CrashReportEntity crashReport)
    {
        var exceptions = crashReport.Exceptions.OrderBy(x => x.OrderIndex);
        foreach (var exception in exceptions)
        {
            if (exception.InvolvedModuleId is null) continue;

            if (IsABIException(exception))
            {
                yield return new ModuleSuggestedFix
                {
                    ModuleId = exception.InvolvedModuleId.Value,
                    Type = ModuleSuggestedFixType.Update,
                };
            }
        }
    }

    public async IAsyncEnumerable<ModuleSuggestedFix> GetModuleSuggestionsAsync(CrashReportId crashReportId, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var unitOfRead = _unitOfWorkFactory.CreateUnitOfRead();

        var crashReport = await unitOfRead.Query<CrashReportEntity>().Where(e => e.Id == crashReportId).FirstOrDefaultAsync(ct);
        if (crashReport is null) yield break;

        foreach (var fix in GetModuleSuggestions(crashReport))
            yield return fix;
    }

    public async IAsyncEnumerable<ModuleUpdate> GetModuleUpdatesAsync(CrashReportId crashReportId, [EnumeratorCancellation] CancellationToken ct)
    {
        // Module update suggestions are not implemented for Bannerlord.
        yield break;
    }

    public async Task<CompatibilityScoreModel?> GetCompatibilityScoreAsync(CompatibilityScoreRequest crashReport, CancellationToken ct)
    {
        var toExclude = new HashSet<ModuleId>
        {
            ModuleId.From("Native"),
            ModuleId.From("SandBoxCore"),
            ModuleId.From("Sandbox"),
            ModuleId.From("StoryMode"),
            ModuleId.From("BirthAndDeath"),
            ModuleId.From("CustomBattle"),
            ModuleId.From("Multiplayer"),
        };
        var comparer = new ApplicationVersionComparer();
        return new CompatibilityScoreModel
        {
            Modules = await GetCompatibilityScoresAsync(crashReport with
            {
                Modules = crashReport.Modules.Where(x => !toExclude.Contains(x.ModuleId)).ToArray(),
            },
                (x, y) =>
                {
                    return y
                        ? x.OrderBy(z => ApplicationVersion.TryParse(z.Value, out var v) ? v : ApplicationVersion.Empty, comparer)
                        : x.OrderByDescending(z => ApplicationVersion.TryParse(z.Value, out var v) ? v : ApplicationVersion.Empty, comparer);
                },
                (x, y) =>
                {
                    var avX = ApplicationVersion.TryParse(x.Value, out var vX) ? vX : ApplicationVersion.Empty;
                    var avY = ApplicationVersion.TryParse(y.Value, out var vY) ? vY : ApplicationVersion.Empty;
                    return comparer.Compare(avX, avY);
                }, ct).ToListAsync(ct),
        };
    }

    private async IAsyncEnumerable<CompatibilityScoreResultModuleEntry> GetCompatibilityScoresAsync(
        CompatibilityScoreRequest data,
        Func<IEnumerable<ModuleVersion>, bool, IOrderedEnumerable<ModuleVersion>> orderBy,
        Func<ModuleVersion, ModuleVersion, int> comparer,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var gameVersion = data.GameVersion;
        var currentModules = data.Modules;

        var moduleIds = currentModules.Select(x => x.ModuleId).ToArray();
        var allRawScoresForAllModules = await GetAllRawScoresForAllModulesAsync(gameVersion, moduleIds, ct);

        var allScoresForAllModules = allRawScoresForAllModules.Select(x =>
        {
            var moduleVersionsOrdered = orderBy(x.RawScores.Select(y => y.ModuleVersion), true).ToArray();
            var totalCountMax = x.RawScores.Max(y => y.TotalCount);
            return new
            {
                ModuleId = x.ModuleId,
                Scores = x.RawScores.Select(y => new
                {
                    ModuleVersion = y.ModuleVersion,
                    RawScore = y.RawScore,
                    WeightTotalCount = (double) y.TotalCount / (double) totalCountMax,
                    WeightModuleVersion = (double) (Array.IndexOf(moduleVersionsOrdered, y.ModuleVersion) + 1) / (double) moduleVersionsOrdered.Length,
                }).Select(y => new
                {
                    ModuleVersion = y.ModuleVersion,
                    ScoreWeighted = 1d - (y.RawScore * y.WeightTotalCount * y.WeightModuleVersion),
                }).ToArray(),
            };
        }).ToArray();

        const double threshold = 0.15;
        foreach (var module in allScoresForAllModules)
        {
            var bestScore = module.Scores.Max(x => x.ScoreWeighted);

            var currentVersion = currentModules.First(x => x.ModuleId == module.ModuleId).ModuleVersion;
            var currentVersionScore = module.Scores.FirstOrDefault(x => x.ModuleVersion == currentVersion)?.ScoreWeighted ?? 0d;

            var versionsWithinBestScoreTreshold = module.Scores.Where(x => Math.Abs(x.ScoreWeighted - bestScore) <= threshold);
            var recommendedVersion = orderBy(versionsWithinBestScoreTreshold.Select(x => x.ModuleVersion), false).First();
            var recommendedVersionScore = module.Scores.First(x => x.ModuleVersion == recommendedVersion).ScoreWeighted;

            if (comparer(currentVersion, recommendedVersion) >= 0 && Math.Abs(currentVersionScore - bestScore) <= threshold)
            {
                // The recommended version is older but the current one is within the threshold; keep the current one.
                yield return new CompatibilityScoreResultModuleEntry
                {
                    ModuleId = module.ModuleId,
                    Compatibility = Math.Round(currentVersionScore * 100, 2, MidpointRounding.ToNegativeInfinity),
                    RecommendedCompatibility = null,
                    RecommendedModuleVersion = null,
                };
            }
            else
            {
                // The recommended version is newer, or the current one is outside the threshold; recommend it.
                yield return new CompatibilityScoreResultModuleEntry
                {
                    ModuleId = module.ModuleId,
                    Compatibility = Math.Round(currentVersionScore * 100, 2, MidpointRounding.ToNegativeInfinity),
                    RecommendedCompatibility = Math.Round(recommendedVersionScore * 100, 2, MidpointRounding.ToNegativeInfinity),
                    RecommendedModuleVersion = recommendedVersion,
                };
            }
        }
    }

    private async Task<IList<StatisticsRawScoresForModuleModel>> GetAllRawScoresForAllModulesAsync(GameVersion gameVersion, ModuleId[] moduleIds, CancellationToken ct)
    {
        await using var unitOfRead = _unitOfWorkFactory.CreateUnitOfRead();

        return await unitOfRead.Query<StatisticsCrashScoreInvolvedEntity>()
            .Where(x => x.GameVersion == gameVersion && moduleIds.Contains(x.ModuleId))
            .GroupBy(x => x.ModuleId)
            .Select(x => new StatisticsRawScoresForModuleModel
            {
                ModuleId = x.Key,
                RawScores = x.OrderBy(y => y.Score).Select(y => new RawScoreForModuleVersionModel
                {
                    ModuleVersion = y.ModuleVersion,
                    RawScore = y.Score,
                    TotalCount = y.TotalCount,
                }).Take(10).ToArray(),
            }).ToListAsync(ct);
    }
}