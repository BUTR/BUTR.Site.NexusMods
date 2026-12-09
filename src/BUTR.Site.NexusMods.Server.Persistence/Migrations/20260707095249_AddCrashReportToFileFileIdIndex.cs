using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrashReportToFileFileIdIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_crash_report_to_file_tenant_file_id",
                schema: "crash_report",
                table: "crash_report_to_file",
                columns: new[] { "tenant", "file_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_crash_report_to_file_tenant_file_id",
                schema: "crash_report",
                table: "crash_report_to_file");
        }
    }
}