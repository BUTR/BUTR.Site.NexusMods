using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropRedundantPkIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_involved_tenant_id_involved_index",
                schema: "crash_report",
                table: "crash_report_search_involved");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_search_tenant_id",
                schema: "crash_report",
                table: "crash_report_search");

            migrationBuilder.DropIndex(
                name: "IX_crash_report_tenant_id",
                schema: "crash_report",
                table: "crash_report");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_involved_tenant_id_involved_index",
                schema: "crash_report",
                table: "crash_report_search_involved",
                columns: new[] { "tenant", "id", "involved_index" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_search_tenant_id",
                schema: "crash_report",
                table: "crash_report_search",
                columns: new[] { "tenant", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_tenant_id",
                schema: "crash_report",
                table: "crash_report",
                columns: new[] { "tenant", "id" });
        }
    }
}