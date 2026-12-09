using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Linq;
using System.Text;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportSearchEntity : ITenantEntity
{
    public static CrashReportSearchEntity Create(CrashReportEntity crashReport)
    {
        var lastExceptionTypeId = crashReport.Exceptions.MaxBy(x => x.OrderIndex)?.ExceptionTypeId ?? ExceptionTypeId.None;
        var involved = crashReport.Modules
            .Where(x => x.InvolvedIndex != null)
            .OrderBy(x => x.InvolvedIndex!.Value)
            .ToList();

        var entity = new CrashReportSearchEntity
        {
            Id = crashReport.Id,
            TenantId = crashReport.TenantId,
            Version = crashReport.Version,
            GameVersion = crashReport.GameVersion,
            LastExceptionTypeId = lastExceptionTypeId,
            Exception = crashReport.Exception,
            Url = crashReport.Url,
            CreatedAt = crashReport.CreatedAt,
            Fingerprint = ComputeFingerprint(lastExceptionTypeId, crashReport.Exception, involved),
            FixedIn = null,
            TopInvolvedModuleId = involved.Count > 0 ? (string) involved[0].ModuleId : string.Empty,
            ModuleIds = crashReport.Modules.Select(x => (string) x.ModuleId).ToArray(),
            ModPairs = crashReport.Modules
                .Where(x => x.ModProviderType != null && x.ModId != null)
                .Select(x => $"{(int) x.ModProviderType!.Value}_{x.ModId!.Value}")
                .ToArray(),
            InvolvedModuleIds = involved.Select(x => (string) x.ModuleId).ToArray(),
            // Index-aligned with InvolvedModuleIds: a missing version is "" rather than a skipped
            // slot, so the two arrays can be zipped back into ModuleIdToVersion without a join.
            InvolvedModuleVersions = involved.Select(x => x.ModuleVersion is { } v ? (string) v : string.Empty).ToArray(),
            InvolvedModuleVersionPairs = involved
                .Where(x => x.ModuleVersion != null)
                .Select(x => $"{(string) x.ModuleId}@{(string) x.ModuleVersion!.Value}")
                .ToArray(),
        };
        entity._involvedModules.AddRange(involved
            .Select(x => new CrashReportSearchInvolvedEntity
            {
                Id = x.CrashReportId,
                TenantId = x.TenantId,
                InvolvedIndex = x.InvolvedIndex!.Value,
                ModuleId = x.ModuleId,
                ModuleVersion = x.ModuleVersion,
            }));
        return entity;
    }

    private static string ComputeFingerprint(ExceptionTypeId lastExceptionTypeId, string exceptionText, IEnumerable<CrashReportToModuleEntity> involved)
    {
        var frames = (exceptionText ?? string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.StartsWith("at ", StringComparison.Ordinal))
            .Take(5);
        var parts = new List<string> { (string) lastExceptionTypeId };
        parts.AddRange(frames);
        parts.AddRange(involved
            .Select(x => $"{(string) x.ModuleId}:{(string) x.ModuleVersion}")
            .OrderBy(x => x, StringComparer.Ordinal));

        var hash = XxHash64.HashToUInt64(Encoding.UTF8.GetBytes(string.Join('\n', parts)));
        return CrockfordBase32.Encode(hash);
    }

    [IsIdentity]
    public required CrashReportId Id { get; init; }

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    public required CrashReportVersion Version { get; init; }

    public required GameVersion GameVersion { get; init; }

    public required ExceptionTypeId LastExceptionTypeId { get; init; }

    public required string Exception { get; init; }

    public required string Fingerprint { get; set; }

    public required string TopInvolvedModuleId { get; set; }

    public string? FixedIn { get; init; }

    public required CrashReportUrl Url { get; init; }

    public required Instant CreatedAt { get; init; }

    public required string[] ModuleIds { get; init; }

    public required string[] ModPairs { get; init; }

    /// <summary>
    /// Involved modules flattened onto the search row, ordered by involved index. These exist so the
    /// list query needs no join to <see cref="CrashReportSearchInvolvedEntity"/> and so the module
    /// filters resolve against a GIN index instead of a correlated subquery.
    /// <see cref="InvolvedModuleVersions"/> is index-aligned with <see cref="InvolvedModuleIds"/>
    /// (empty string where a module has no version); <see cref="InvolvedModuleVersionPairs"/> omits
    /// versionless modules, matching the shape the API returns.
    /// </summary>
    public required string[] InvolvedModuleIds { get; init; }

    public required string[] InvolvedModuleVersions { get; init; }

    public required string[] InvolvedModuleVersionPairs { get; init; }

    private readonly List<CrashReportSearchInvolvedEntity> _involvedModules = [];
    public IReadOnlyCollection<CrashReportSearchInvolvedEntity> InvolvedModules => _involvedModules;

    private readonly List<AppUserCrashReportFeedbackEntity> _userFeedbacks = [];
    public IReadOnlyCollection<AppUserCrashReportFeedbackEntity> UserFeedbacks => _userFeedbacks;
}