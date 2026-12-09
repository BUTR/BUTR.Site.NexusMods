using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <summary>
    /// The grouped view shows the top module, so it should show which build of it crashed — the version is
    /// group-level data for the same reason the module is (both are hashed into the fingerprint).
    /// </summary>
    public partial class AddTopModuleVersionToCrashReportGroupSearch : Migration
    {
        /// <summary>Must be a power of two — the slice predicate masks with <c>BackfillSlices - 1</c>.</summary>
        private const int BackfillSlices = 8;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "top_involved_module_version",
                schema: "crash_report",
                table: "crash_report_group_search",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Joined on the stored top module id, not just the fingerprint, so the version is guaranteed to
            // be one that module actually reported. Index 1 of the aligned array is the top module's version
            // (Postgres arrays are 1-based; involved index 0 is the top module). Groups whose reports carry
            // no involved modules keep the '' default.
            for (var slice = 0; slice < BackfillSlices; slice++)
            {
                migrationBuilder.Sql($"""
                    UPDATE crash_report.crash_report_group_search g
                    SET top_involved_module_version = v.version
                    FROM (
                        SELECT s.tenant,
                               s.fingerprint,
                               s.top_involved_module_id,
                               min(COALESCE(s.involved_module_versions[1], '')) AS version
                        FROM crash_report.crash_report_search s
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint, s.top_involved_module_id
                    ) v
                    WHERE g.tenant = v.tenant
                      AND g.fingerprint = v.fingerprint
                      AND g.top_involved_module_id = v.top_involved_module_id;
                    """);
            }

            migrationBuilder.Sql("ANALYZE crash_report.crash_report_group_search;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "top_involved_module_version",
                schema: "crash_report",
                table: "crash_report_group_search");
        }
    }
}