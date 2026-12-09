using Microsoft.EntityFrameworkCore.Migrations;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ModListingOptionalMod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing");

            migrationBuilder.AlterColumn<Guid>(
                name: "mod_id",
                schema: "mod",
                table: "mod_listing",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing");

            migrationBuilder.AlterColumn<Guid>(
                name: "mod_id",
                schema: "mod",
                table: "mod_listing",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_mod_listing_mod_tenant_mod_id",
                schema: "mod",
                table: "mod_listing",
                columns: new[] { "tenant", "mod_id" },
                principalSchema: "mod",
                principalTable: "mod",
                principalColumns: new[] { "tenant", "mod_id" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}