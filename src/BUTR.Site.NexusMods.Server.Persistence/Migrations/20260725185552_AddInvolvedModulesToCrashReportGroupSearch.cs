using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <summary>
    /// Lets the grouped view answer the module filter: a fingerprint is hashed from its involved module
    /// ids and versions, so those describe the group and not just the individual report.
    /// <para>
    /// Separate from <c>AddCrashReportGroupSearch</c> rather than folded into it, because that migration
    /// has already been applied — editing it would leave existing databases without these columns while
    /// making a fresh one create them twice.
    /// </para>
    /// </summary>
    public partial class AddInvolvedModulesToCrashReportGroupSearch : Migration
    {
        /// <summary>Must be a power of two — the slice predicate masks with <c>BackfillSlices - 1</c>.</summary>
        private const int BackfillSlices = 8;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "involved_module_ids",
                schema: "crash_report",
                table: "crash_report_group_search",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<string[]>(
                name: "involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_group_search",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            // Backfill the existing rollup rows before the GIN indexes exist, so each is built once over
            // final data. The union across a fingerprint's members is what the maintenance path writes;
            // for these columns it equals the members' shared set, since both are inputs to the hash.
            // Sliced by fingerprint hash to stay inside the 30 s per-command budget, sharing the
            // migration transaction so the backfill remains all-or-nothing.
            for (var slice = 0; slice < BackfillSlices; slice++)
            {
                migrationBuilder.Sql($"""
                    UPDATE crash_report.crash_report_group_search g
                    SET involved_module_ids = COALESCE(i.ids, ARRAY[]::text[]),
                        involved_module_version_pairs = COALESCE(p.pairs, ARRAY[]::text[])
                    FROM (
                        SELECT s.tenant, s.fingerprint
                        FROM crash_report.crash_report_search s
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint
                    ) b
                    LEFT JOIN (
                        SELECT s.tenant, s.fingerprint, array_agg(DISTINCT u.module_id) AS ids
                        FROM crash_report.crash_report_search s
                        CROSS JOIN LATERAL unnest(s.involved_module_ids) AS u(module_id)
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint
                    ) i ON i.tenant = b.tenant AND i.fingerprint = b.fingerprint
                    LEFT JOIN (
                        SELECT s.tenant, s.fingerprint, array_agg(DISTINCT u.pair) AS pairs
                        FROM crash_report.crash_report_search s
                        CROSS JOIN LATERAL unnest(s.involved_module_version_pairs) AS u(pair)
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint
                    ) p ON p.tenant = b.tenant AND p.fingerprint = b.fingerprint
                    WHERE g.tenant = b.tenant AND g.fingerprint = b.fingerprint;
                    """);
            }

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_group_search_involved_module_ids",
                schema: "crash_report",
                table: "crash_report_group_search",
                column: "involved_module_ids")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_group_search_involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_group_search",
                column: "involved_module_version_pairs")
                .Annotation("Npgsql:IndexMethod", "GIN");

            // The planner has no statistics for columns that did not exist a moment ago.
            migrationBuilder.Sql("ANALYZE crash_report.crash_report_group_search;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_crash_report_group_search_involved_module_ids",
                schema: "crash_report",
                table: "crash_report_group_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_group_search_involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_group_search");

            migrationBuilder.DropColumn(
                name: "involved_module_ids",
                schema: "crash_report",
                table: "crash_report_group_search");

            migrationBuilder.DropColumn(
                name: "involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_group_search");
        }
    }
}