using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DenormaliseInvolvedModulesOntoCrashReportSearch : Migration
    {
        /// <summary>Must be a power of two — the slice predicate masks with <c>BackfillSlices - 1</c>.</summary>
        private const int BackfillSlices = 8;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "involved_module_ids",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<string[]>(
                name: "involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<string[]>(
                name: "involved_module_versions",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            // Backfill before the GIN indexes exist, so they are built once over final data instead
            // of being maintained across a ~292k-row rewrite. Rows with no involved modules keep the
            // '{}' column default. involved_module_versions stays index-aligned with the ids ('' for
            // a versionless module); the pairs array omits those, matching the existing API shape.
            //
            // Sliced by a hash of the report id: as one statement the update exceeds the 30s Npgsql
            // command timeout. Each slice is a separate command with its own budget; they still share
            // the migration transaction, so the backfill remains all-or-nothing.
            for (var slice = 0; slice < BackfillSlices; slice++)
            {
                migrationBuilder.Sql($"""
                    UPDATE crash_report.crash_report_search s
                    SET involved_module_ids           = a.ids,
                        involved_module_versions      = a.versions,
                        involved_module_version_pairs = a.pairs
                    FROM (
                        SELECT i.tenant,
                               i.id,
                               array_agg(i.module_id::text ORDER BY i.involved_index) AS ids,
                               array_agg(COALESCE(i.module_version::text, '') ORDER BY i.involved_index) AS versions,
                               COALESCE(
                                   array_agg(i.module_id::text || '@' || i.module_version::text ORDER BY i.involved_index)
                                       FILTER (WHERE i.module_version IS NOT NULL),
                                   ARRAY[]::text[]) AS pairs
                        FROM crash_report.crash_report_search_involved i
                        WHERE (hashtext(i.id::text) & {BackfillSlices - 1}) = {slice}
                        GROUP BY i.tenant, i.id
                    ) a
                    WHERE s.tenant = a.tenant AND s.id = a.id;
                    """);
            }

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_involved_module_ids",
                schema: "crash_report",
                table: "crash_report_search",
                column: "involved_module_ids")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_search",
                column: "involved_module_version_pairs")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_involved_module_versions",
                schema: "crash_report",
                table: "crash_report_search",
                column: "involved_module_versions")
                .Annotation("Npgsql:IndexMethod", "GIN");

            // The planner has no statistics for columns that did not exist a moment ago.
            migrationBuilder.Sql("ANALYZE crash_report.crash_report_search;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_involved_module_ids",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_involved_module_versions",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropColumn(
                name: "involved_module_ids",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropColumn(
                name: "involved_module_version_pairs",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropColumn(
                name: "involved_module_versions",
                schema: "crash_report",
                table: "crash_report_search");
        }
    }
}