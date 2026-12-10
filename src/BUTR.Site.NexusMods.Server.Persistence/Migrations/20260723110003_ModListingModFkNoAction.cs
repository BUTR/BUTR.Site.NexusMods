using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ModListingModFkNoAction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing");

            migrationBuilder.AddForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing",
                columns: new[] { "tenant", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod",
                principalColumns: new[] { "tenant", "mod_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing");

            migrationBuilder.AddForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing",
                columns: new[] { "tenant", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod",
                principalColumns: new[] { "tenant", "mod_id" },
                onDelete: ReferentialAction.SetNull);
        }
    }
}