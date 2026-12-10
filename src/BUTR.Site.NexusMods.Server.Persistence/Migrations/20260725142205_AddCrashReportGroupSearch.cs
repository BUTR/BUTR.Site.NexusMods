using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrashReportGroupSearch : Migration
    {
        /// <summary>Must be a power of two — the slice predicate masks with <c>BackfillSlices - 1</c>.</summary>
        private const int BackfillSlices = 8;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crash_report_group_search",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    fingerprint = table.Column<string>(type: "text", nullable: false),
                    count = table.Column<int>(type: "integer", nullable: false),
                    latest_date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    last_exception_type_id = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    top_involved_module_id = table.Column<string>(type: "text", nullable: false),
                    module_ids = table.Column<string[]>(type: "text[]", nullable: false),
                    mod_pairs = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_group_search", x => new { x.tenant, x.fingerprint });
                    table.ForeignKey(
                        name: "FK_crash_report_group_search_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Backfill before the indexes exist, so they are built once over final data. The module /
            // mod-pair arrays are the DISTINCT union over the group's members (visibility is array
            // overlap against them); the scalar aggregates mirror what the grouped query used to
            // compute per page load. Exception type and top module feed the fingerprint hash, so
            // min() just picks the shared value.
            //
            // Sliced by a hash of the fingerprint: the unnest over ~369k rows' module arrays is the
            // expensive part and a single statement risks the 30s Npgsql command timeout. The slices
            // share the migration transaction, so the backfill remains all-or-nothing.
            for (var slice = 0; slice < BackfillSlices; slice++)
            {
                migrationBuilder.Sql($"""
                    INSERT INTO crash_report.crash_report_group_search
                        (tenant, fingerprint, "count", latest_date_of_creation, last_exception_type_id, top_involved_module_id, module_ids, mod_pairs)
                    SELECT b.tenant,
                           b.fingerprint,
                           b.member_count,
                           b.latest,
                           b.exception_type,
                           b.top_module,
                           COALESCE(m.ids, ARRAY[]::text[]),
                           COALESCE(p.ids, ARRAY[]::text[])
                    FROM (
                        SELECT s.tenant,
                               s.fingerprint,
                               count(*) AS member_count,
                               max(s.date_of_creation) AS latest,
                               min(s.first_exception_type_id) AS exception_type,
                               min(s.top_involved_module_id) AS top_module
                        FROM crash_report.crash_report_search s
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint
                    ) b
                    LEFT JOIN (
                        SELECT s.tenant, s.fingerprint, array_agg(DISTINCT u.module_id) AS ids
                        FROM crash_report.crash_report_search s
                        CROSS JOIN LATERAL unnest(s.module_ids) AS u(module_id)
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint
                    ) m ON m.tenant = b.tenant AND m.fingerprint = b.fingerprint
                    LEFT JOIN (
                        SELECT s.tenant, s.fingerprint, array_agg(DISTINCT u.mod_pair) AS ids
                        FROM crash_report.crash_report_search s
                        CROSS JOIN LATERAL unnest(s.mod_pairs) AS u(mod_pair)
                        WHERE s.fingerprint <> '' AND (hashtext(s.fingerprint) & {BackfillSlices - 1}) = {slice}
                        GROUP BY s.tenant, s.fingerprint
                    ) p ON p.tenant = b.tenant AND p.fingerprint = b.fingerprint;
                    """);
            }

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_group_search_mod_pairs",
                schema: "crash_report",
                table: "crash_report_group_search",
                column: "mod_pairs")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_group_search_module_ids",
                schema: "crash_report",
                table: "crash_report_group_search",
                column: "module_ids")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_group_search_tenant_count",
                schema: "crash_report",
                table: "crash_report_group_search",
                columns: new[] { "tenant", "count" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_group_search_tenant_latest_date_of_creation_fi~",
                schema: "crash_report",
                table: "crash_report_group_search",
                columns: new[] { "tenant", "latest_date_of_creation", "fingerprint" },
                descending: new[] { false, true, false });

            // The planner has no statistics for a table that did not exist a moment ago.
            migrationBuilder.Sql("ANALYZE crash_report.crash_report_group_search;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crash_report_group_search",
                schema: "crash_report");
        }
    }
}