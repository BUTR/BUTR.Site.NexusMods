using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrashReportProcessedFile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crash_report_processed_file",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    file_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "natural"),
                    status = table.Column<int>(type: "integer", nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    date_of_processing = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_processed_file", x => new { x.tenant, x.file_id });
                    table.CheckConstraint("CK_crash_report_processed_file_status_Enum", "status BETWEEN 0 AND 2");
                    table.ForeignKey(
                        name: "FK_crash_report_processed_file_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Preserve the existing ignore list: each ignored file becomes a terminal 'Ignored' (status 0)
            // processed-file row. Without this backfill the scanner refetches and reparses the entire
            // previously-ignored backlog on the next run.
            migrationBuilder.Sql(
                """
                INSERT INTO "crash_report"."crash_report_processed_file" (tenant, file_id, status, attempt_count, date_of_processing)
                SELECT tenant, file_id, 0, 0, now()
                FROM "crash_report"."crash_report_to_file_ignored";
                """);

            migrationBuilder.DropTable(
                name: "crash_report_to_file_ignored",
                schema: "crash_report");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crash_report_to_file_ignored",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    file_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "natural")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_to_file_ignored", x => new { x.tenant, x.file_id });
                    table.ForeignKey(
                        name: "FK_crash_report_to_file_ignored_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Restore the ignore list from the terminal 'Ignored' (status 0) processed-file rows.
            migrationBuilder.Sql(
                """
                INSERT INTO "crash_report"."crash_report_to_file_ignored" (tenant, file_id)
                SELECT tenant, file_id
                FROM "crash_report"."crash_report_processed_file"
                WHERE status = 0;
                """);

            migrationBuilder.DropTable(
                name: "crash_report_processed_file",
                schema: "crash_report");
        }
    }
}