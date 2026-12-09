using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <summary>
    /// Puts <c>crash_report_group_search.game_versions</c> back into version order.
    /// <para>
    /// The column was introduced ordered, but the writers that maintained it afterwards did not re-sort:
    /// <c>CreateDelta</c> took Distinct() in report order and <c>MergedWith</c> appended newly seen builds
    /// via Union(). So every row merged since then holds arrival order, and the grouped view — which reads
    /// the last element as the newest build a fingerprint crashed on — named whichever build happened to be
    /// reported last. The writers order correctly now; this repairs the rows they already wrote instead of
    /// waiting for the reconciliation job to rewrite them one sweep at a time.
    /// </para>
    /// <para>Data-only: no schema change, so the model snapshot is unchanged.</para>
    /// </summary>
    public partial class ReorderCrashReportGroupSearchGameVersions : Migration
    {
        /// <summary>Must be a power of two — the slice predicate masks with <c>ReorderSlices - 1</c>.</summary>
        private const int ReorderSlices = 8;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ordered under the `natural` collation (ICU und-u-kn-true) so v1.2.9 precedes v1.2.11, matching
            // both the original backfill and NaturalStringComparer on the write path. The collation has to be
            // named explicitly here: it lives on crash_report_search.game_version, not on this text[] column.
            //
            // Only rows whose order actually differs are written (`g.game_versions <> s.sorted`), which keeps
            // this cheap on a table where ~90% of rows hold a single version, and makes it idempotent. Sliced
            // to stay inside the 30 s per-command budget, as the original backfill was.
            for (var slice = 0; slice < ReorderSlices; slice++)
            {
                migrationBuilder.Sql($"""
                    UPDATE crash_report.crash_report_group_search g
                    SET game_versions = s.sorted
                    FROM (
                        SELECT r.tenant,
                               r.fingerprint,
                               array_agg(v ORDER BY v COLLATE "natural") AS sorted
                        FROM crash_report.crash_report_group_search r
                        CROSS JOIN LATERAL unnest(r.game_versions) AS v
                        WHERE array_length(r.game_versions, 1) > 1
                          AND (hashtext(r.fingerprint) & {ReorderSlices - 1}) = {slice}
                        GROUP BY r.tenant, r.fingerprint
                    ) s
                    WHERE g.tenant = s.tenant
                      AND g.fingerprint = s.fingerprint
                      AND g.game_versions <> s.sorted;
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the previous state was whatever order reports arrived in, which is not
            // reconstructable and was never the intended contract.
        }
    }
}