using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System.Collections.Generic;
using System.Linq;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Per-fingerprint rollup of <see cref="CrashReportSearchEntity"/>, so the grouped crash-report view
/// reads precomputed rows instead of aggregating the search table on every page load.
/// <see cref="ModuleIds"/> and <see cref="ModPairs"/> are the union over all member reports: a user
/// sees a group when at least one member is visible to them, which is array overlap against the union.
/// Aggregates are global for the group, not per-viewer.
/// Maintained by merge on ingest and healed exactly by the search reconciliation job.
/// </summary>
public sealed partial class CrashReportGroupSearchEntity : ITenantEntity
{
    /// <summary>
    /// The rollup contribution of a set of member reports sharing one fingerprint. <see cref="Count"/>
    /// is the delta the upsert adds on conflict, so a concurrent writer cannot lose the increment.
    /// Exception type is constant across members, since it feeds the fingerprint hash.
    /// </summary>
    public static CrashReportGroupSearchEntity CreateDelta(IReadOnlyCollection<CrashReportSearchEntity> members)
    {
        // Ties broken by id, so a rebuild picks the same member whatever order the rows arrive in.
        var newest = members.MaxBy(x => (x.CreatedAt, x.Id))!;
        return new()
        {
            TenantId = newest.TenantId,
            Fingerprint = newest.Fingerprint,
            Count = members.Count,
            LatestCreatedAt = newest.CreatedAt,
            LastExceptionTypeId = newest.LastExceptionTypeId,
            TopInvolvedModuleId = newest.TopInvolvedModuleId,
            // Index 0 of the aligned arrays is the top module; taken from the same member as the id above.
            TopInvolvedModuleVersion = newest.InvolvedModuleVersions.Length > 0 ? newest.InvolvedModuleVersions[0] : string.Empty,
            // Ordered as well as deduplicated: see the remarks on GameVersions.
            GameVersions = members.Select(x => (string) x.GameVersion).Distinct().Order(NaturalStringComparer.Instance).ToArray(),
            ModuleIds = members.SelectMany(x => x.ModuleIds).Distinct().ToArray(),
            ModPairs = members.SelectMany(x => x.ModPairs).Distinct().ToArray(),
            InvolvedModuleIds = members.SelectMany(x => x.InvolvedModuleIds).Distinct().ToArray(),
            InvolvedModuleVersionPairs = members.SelectMany(x => x.InvolvedModuleVersionPairs).Distinct().ToArray(),
        };
    }

    /// <summary>
    /// Folds a delta into this row; <see cref="Count"/> stays the delta's, the upsert adds it to the stored value.
    /// </summary>
    public CrashReportGroupSearchEntity MergedWith(CrashReportGroupSearchEntity delta) => new()
    {
        TenantId = TenantId,
        Fingerprint = Fingerprint,
        Count = delta.Count,
        LatestCreatedAt = delta.LatestCreatedAt > LatestCreatedAt ? delta.LatestCreatedAt : LatestCreatedAt,
        LastExceptionTypeId = LastExceptionTypeId,
        TopInvolvedModuleId = delta.LatestCreatedAt > LatestCreatedAt ? delta.TopInvolvedModuleId : TopInvolvedModuleId,
        TopInvolvedModuleVersion = delta.LatestCreatedAt > LatestCreatedAt ? delta.TopInvolvedModuleVersion : TopInvolvedModuleVersion,
        // Re-ordered on every merge: Union() alone would leave a late report's older build in arrival order.
        GameVersions = GameVersions.Union(delta.GameVersions).Order(NaturalStringComparer.Instance).ToArray(),
        ModuleIds = ModuleIds.Union(delta.ModuleIds).ToArray(),
        ModPairs = ModPairs.Union(delta.ModPairs).ToArray(),
        InvolvedModuleIds = InvolvedModuleIds.Union(delta.InvolvedModuleIds).ToArray(),
        InvolvedModuleVersionPairs = InvolvedModuleVersionPairs.Union(delta.InvolvedModuleVersionPairs).ToArray(),
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required string Fingerprint { get; init; }

    public required int Count { get; init; }

    public required Instant LatestCreatedAt { get; init; }

    public required ExceptionTypeId LastExceptionTypeId { get; init; }

    /// <summary>
    /// Top involved module of the group's newest report. Modules are not part of the fingerprint, so
    /// members can differ; <see cref="InvolvedModuleIds"/> holds them all.
    /// </summary>
    public required string TopInvolvedModuleId { get; init; }

    /// <summary>
    /// Version of <see cref="TopInvolvedModuleId"/>, or empty where that module reported none. Always
    /// taken from the same member report as the id, so the two describe one module build.
    /// </summary>
    public required string TopInvolvedModuleVersion { get; init; }

    /// <summary>
    /// Every game version the group's reports came from. Game version is not part of the fingerprint hash,
    /// so a group can span several; the full set is kept so the filter means "a report in this group ran
    /// that version".
    /// </summary>
    /// <remarks>
    /// Kept in ascending natural version order, so the last element is the newest build the group crashed on.
    /// <see cref="NaturalStringComparer"/> must agree with the SQL backfill, which orders under the
    /// <c>natural</c> collation (ICU <c>und-u-kn-true</c>); an ordinal sort would put <c>v1.2.9</c> after
    /// <c>v1.2.11</c>. Both <see cref="CreateDelta"/> and <see cref="MergedWith"/> re-order.
    /// </remarks>
    public required string[] GameVersions { get; init; }

    public required string[] ModuleIds { get; init; }

    public required string[] ModPairs { get; init; }

    /// <summary>
    /// The group's involved modules and their <c>ModuleId@Version</c> pairs, so the grouped view can
    /// answer the same module filter the per-report list does.
    /// </summary>
    /// <remarks>
    /// Unions over the members: involved modules are not part of the fingerprint, so the filter means
    /// "a report in this group involved X".
    /// </remarks>
    public required string[] InvolvedModuleIds { get; init; }

    public required string[] InvolvedModuleVersionPairs { get; init; }
}