using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CollapseByOwnerLinkType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_user_linked_mod_link_type_Enum",
                schema: "user",
                table: "user_linked_mod");

            migrationBuilder.DropCheckConstraint(
                name: "CK_mod_user_linked_mod_link_type_Enum",
                schema: "mod",
                table: "mod_user_linked_mod");

            migrationBuilder.DropCheckConstraint(
                name: "CK_mod_listing_link_type_Enum",
                schema: "mod",
                table: "mod_listing");

            migrationBuilder.DropCheckConstraint(
                name: "CK_integration_linked_listing_link_type_Enum",
                schema: "user",
                table: "integration_linked_listing");

            // Collapse retired ByOwner (2) into ByAPIConfirmation (3) — both were provider-API-confirmed
            // ownership. Run while the old check constraints are dropped. Where link_type is part of the
            // PK, drop rows that would collide with an existing ByAPIConfirmation row before promoting.
            migrationBuilder.Sql("""
                DELETE FROM "user".user_linked_mod a
                WHERE a.link_type = 2 AND EXISTS (
                    SELECT 1 FROM "user".user_linked_mod b
                    WHERE b.tenant = a.tenant AND b.user_id = a.user_id AND b.mod_id = a.mod_id AND b.link_type = 3);
                UPDATE "user".user_linked_mod SET link_type = 3 WHERE link_type = 2;

                DELETE FROM "user".integration_linked_listing a
                WHERE a.link_type = 2 AND EXISTS (
                    SELECT 1 FROM "user".integration_linked_listing b
                    WHERE b.tenant = a.tenant AND b.integration_type = a.integration_type AND b.integration_id = a.integration_id
                      AND b.mod_provider_type = a.mod_provider_type AND b.provider_mod_id = a.provider_mod_id AND b.link_type = 3);
                UPDATE "user".integration_linked_listing SET link_type = 3 WHERE link_type = 2;

                DELETE FROM mod.mod_user_linked_mod a
                WHERE a.link_type = 2 AND EXISTS (
                    SELECT 1 FROM mod.mod_user_linked_mod b
                    WHERE b.tenant = a.tenant AND b.user_id = a.user_id AND b.mod_provider_type = a.mod_provider_type
                      AND b.mod_id = a.mod_id AND b.link_type = 3);
                UPDATE mod.mod_user_linked_mod SET link_type = 3 WHERE link_type = 2;

                UPDATE mod.mod_listing SET link_type = 3 WHERE link_type = 2;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_user_linked_mod_link_type_Enum",
                schema: "user",
                table: "user_linked_mod",
                sql: "link_type IN (1, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mod_user_linked_mod_link_type_Enum",
                schema: "mod",
                table: "mod_user_linked_mod",
                sql: "link_type IN (1, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mod_listing_link_type_Enum",
                schema: "mod",
                table: "mod_listing",
                sql: "link_type IN (1, 3, 4)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_integration_linked_listing_link_type_Enum",
                schema: "user",
                table: "integration_linked_listing",
                sql: "link_type IN (1, 3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Schema-only revert: the ByOwner→ByAPIConfirmation data collapse is irreversible (a value of 3
            // could have been either originally), so rows stay at 3 — allowed by the restored BETWEEN bounds.
            migrationBuilder.DropCheckConstraint(
                name: "CK_user_linked_mod_link_type_Enum",
                schema: "user",
                table: "user_linked_mod");

            migrationBuilder.DropCheckConstraint(
                name: "CK_mod_user_linked_mod_link_type_Enum",
                schema: "mod",
                table: "mod_user_linked_mod");

            migrationBuilder.DropCheckConstraint(
                name: "CK_mod_listing_link_type_Enum",
                schema: "mod",
                table: "mod_listing");

            migrationBuilder.DropCheckConstraint(
                name: "CK_integration_linked_listing_link_type_Enum",
                schema: "user",
                table: "integration_linked_listing");

            migrationBuilder.AddCheckConstraint(
                name: "CK_user_linked_mod_link_type_Enum",
                schema: "user",
                table: "user_linked_mod",
                sql: "link_type BETWEEN 1 AND 3");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mod_user_linked_mod_link_type_Enum",
                schema: "mod",
                table: "mod_user_linked_mod",
                sql: "link_type BETWEEN 1 AND 3");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mod_listing_link_type_Enum",
                schema: "mod",
                table: "mod_listing",
                sql: "link_type BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_integration_linked_listing_link_type_Enum",
                schema: "user",
                table: "integration_linked_listing",
                sql: "link_type BETWEEN 1 AND 3");
        }
    }
}