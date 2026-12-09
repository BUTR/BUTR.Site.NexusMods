using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrashReportFingerprint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "module_version",
                schema: "crash_report",
                table: "crash_report_search_involved",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                collation: "natural");

            migrationBuilder.AddColumn<string>(
                name: "fingerprint",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "fixed_in",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "top_involved_module_id",
                schema: "crash_report",
                table: "crash_report_search",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_fingerprint",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "fingerprint" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_tenant_fingerprint",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropColumn(
                name: "module_version",
                schema: "crash_report",
                table: "crash_report_search_involved");

            migrationBuilder.DropColumn(
                name: "fingerprint",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropColumn(
                name: "fixed_in",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropColumn(
                name: "top_involved_module_id",
                schema: "crash_report",
                table: "crash_report_search");
        }
    }
}