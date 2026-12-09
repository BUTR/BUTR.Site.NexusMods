using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeferredModFileProcessStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_mod_processed_file_status_Enum",
                schema: "mod",
                table: "mod_processed_file");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mod_processed_file_status_Enum",
                schema: "mod",
                table: "mod_processed_file",
                sql: "status BETWEEN 0 AND 3");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_mod_processed_file_status_Enum",
                schema: "mod",
                table: "mod_processed_file");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mod_processed_file_status_Enum",
                schema: "mod",
                table: "mod_processed_file",
                sql: "status BETWEEN 0 AND 2");
        }
    }
}