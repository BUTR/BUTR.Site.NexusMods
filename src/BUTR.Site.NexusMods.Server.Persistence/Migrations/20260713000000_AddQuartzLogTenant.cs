using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuartzLogTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Execution logs are now tenant-scoped (stamped from the job's tenant group).
            // Existing rows predate per-tenant jobs; default them to Bannerlord (tenant 1).
            migrationBuilder.AddColumn<byte>(
                name: "tenant",
                schema: "quartz",
                table: "quartz_log",
                type: "smallint",
                nullable: false,
                defaultValue: (byte) 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "tenant",
                schema: "quartz",
                table: "quartz_log");
        }
    }
}