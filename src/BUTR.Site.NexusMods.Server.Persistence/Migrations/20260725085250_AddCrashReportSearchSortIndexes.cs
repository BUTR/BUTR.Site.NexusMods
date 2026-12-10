using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrashReportSearchSortIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_date_of_creation_id",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "date_of_creation", "id" },
                descending: new[] { false, true, false });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_first_exception_type_id_id",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "first_exception_type_id", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_game_version_date_of_creation",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "game_version", "date_of_creation" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_top_involved_module_id_id",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "top_involved_module_id", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_url_id",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "url", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_tenant_date_of_creation_id",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_tenant_first_exception_type_id_id",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_tenant_game_version_date_of_creation",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_tenant_top_involved_module_id_id",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_tenant_url_id",
                schema: "crash_report",
                table: "crash_report_search");
        }
    }
}