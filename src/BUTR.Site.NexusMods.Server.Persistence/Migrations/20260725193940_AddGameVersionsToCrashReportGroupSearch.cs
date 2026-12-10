using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <summary>
    /// Surfaces the game version in the grouped view and lets it filter there. Stored as a set because
    /// game version is not part of the fingerprint hash: 90% of groups have exactly one, but the widest
    /// spans 24, so a single scalar would be a lie for the rest.
    /// </summary>
    public partial class AddGameVersionsToCrashReportGroupSearch : Migration
    {
        /// <summary>Must be a power of two — the slice predicate masks with <c>BackfillSlices - 1</c>.</summary>
        private const int BackfillSlices = 8;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "game_versions",
                schema: "crash_report",
                table: "crash_report_group_search",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            // Sorted ascending under the `natural` collation (ICU und-u-kn-true), so this orders versions
            // numerically — v1.2.9 before v1.2.11, where an ordinal sort would not. CreateDelta/MergedWith
            // keep that order on every subsequent write via NaturalStringComparer, so the last element
            // stays the newest build. Backfilled before the index exists, sliced to stay inside the 30 s
            // per-command budget.
            for (var slice = 0; slice < BackfillSlices; slice++)
            {
                migrationBuilder.Sql($"""
                    UPDATE crash_report.crash_report_group_search g
                    SET game_versions = a.versions
                    FROM (
                        SELECT s.tenant,
                               s.fingerprint,
                               array_agg(DISTINCT s.game_version ORDER BY s.game_version) AS versions
                        FROM crash_report.crash_report_search s
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint
                    ) a
                    WHERE g.tenant = a.tenant AND g.fingerprint = a.fingerprint;
                    """);
            }

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_group_search_game_versions",
                schema: "crash_report",
                table: "crash_report_group_search",
                column: "game_versions")
                .Annotation("Npgsql:IndexMethod", "GIN");

            // The planner has no statistics for a column that did not exist a moment ago.
            migrationBuilder.Sql("ANALYZE crash_report.crash_report_group_search;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_crash_report_group_search_game_versions",
                schema: "crash_report",
                table: "crash_report_group_search");

            migrationBuilder.DropColumn(
                name: "game_versions",
                schema: "crash_report",
                table: "crash_report_group_search");
        }
    }
}