using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuartzLogIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_quartz_log_date_added_utc",
                schema: "quartz",
                table: "quartz_log",
                column: "date_added_utc");

            migrationBuilder.CreateIndex(
                name: "IX_quartz_log_tenant_job_name_fire_time_utc",
                schema: "quartz",
                table: "quartz_log",
                columns: new[] { "tenant", "job_name", "fire_time_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_quartz_log_date_added_utc",
                schema: "quartz",
                table: "quartz_log");

            migrationBuilder.DropIndex(
                name: "IX_quartz_log_tenant_job_name_fire_time_utc",
                schema: "quartz",
                table: "quartz_log");
        }
    }
}