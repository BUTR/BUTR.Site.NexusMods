using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuartzExecutionOutput : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "quartz_output",
                schema: "quartz",
                columns: table => new
                {
                    run_instance_id = table.Column<string>(type: "text", nullable: false),
                    fire_time_utc = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    line_count = table.Column<int>(type: "integer", nullable: false),
                    is_truncated = table.Column<bool>(type: "boolean", nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    date_added_utc = table.Column<Instant>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quartz_output", x => new { x.run_instance_id, x.fire_time_utc });
                });

            migrationBuilder.CreateIndex(
                name: "IX_quartz_output_date_added_utc",
                schema: "quartz",
                table: "quartz_output",
                column: "date_added_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "quartz_output",
                schema: "quartz");
        }
    }
}
