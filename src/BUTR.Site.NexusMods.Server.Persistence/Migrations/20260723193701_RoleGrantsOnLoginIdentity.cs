using Microsoft.EntityFrameworkCore.Migrations;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RoleGrantsOnLoginIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve existing grants across the re-key. The structural ops below drop user_id and require a valid
            // integration_id, so stash the rows and empty the table first, then re-attach each grant to one of the owner's
            // login identities after the new shape is in place.
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE _old_role_grant AS
                SELECT tenant, user_id, role, granted_via, granted_by, date_of_creation FROM "user".user_role_grant;
                DELETE FROM "user".user_role_grant;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_user_role_grant_user_user_id",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropPrimaryKey(
                name: "PK_user_role_grant",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropIndex(
                name: "IX_user_role_grant_tenant_user_id",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropIndex(
                name: "IX_user_role_grant_user_id",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropCheckConstraint(
                name: "CK_user_role_grant_granted_via_Enum",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropColumn(
                name: "user_id",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.RenameColumn(
                name: "granted_via",
                schema: "user",
                table: "user_role_grant",
                newName: "integration_type");

            migrationBuilder.AddColumn<string>(
                name: "integration_id",
                schema: "user",
                table: "user_role_grant",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "",
                collation: "natural");

            migrationBuilder.AddPrimaryKey(
                name: "PK_user_role_grant",
                schema: "user",
                table: "user_role_grant",
                columns: new[] { "tenant", "integration_type", "integration_id", "role" });

            migrationBuilder.CreateIndex(
                name: "IX_user_role_grant_integration_type_integration_id",
                schema: "user",
                table: "user_role_grant",
                columns: new[] { "integration_type", "integration_id" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_user_role_grant_integration_type_Enum",
                schema: "user",
                table: "user_role_grant",
                sql: "integration_type BETWEEN 0 AND 5");

            migrationBuilder.AddForeignKey(
                name: "FK_user_role_grant_integration_integration_type_integration_id",
                schema: "user",
                table: "user_role_grant",
                columns: new[] { "integration_type", "integration_id" },
                principalSchema: "user",
                principalTable: "integration",
                principalColumns: new[] { "integration_type", "integration_id" },
                onDelete: ReferentialAction.Cascade);

            // Re-attach each preserved grant to one of the owner's login identities: prefer the old granted_via when it was a
            // login identity the user still has, else Nexus Mods (1), else Steam (4). Grants for an owner with no login
            // identity (which can't sign in anyway) are dropped. IntegrationType: NexusMods=1, Steam=4.
            migrationBuilder.Sql(
                """
                INSERT INTO "user".user_role_grant (tenant, integration_type, integration_id, role, granted_by, date_of_creation)
                SELECT DISTINCT ON (o.tenant, chosen.integration_type, chosen.integration_id, o.role)
                       o.tenant, chosen.integration_type, chosen.integration_id, o.role, o.granted_by, o.date_of_creation
                FROM _old_role_grant o
                CROSS JOIN LATERAL (
                    SELECT i.integration_type, i.integration_id
                    FROM "user".integration i
                    WHERE i.user_id = o.user_id AND i.integration_type IN (1, 4)
                    ORDER BY (i.integration_type = o.granted_via) DESC,
                             CASE i.integration_type WHEN 1 THEN 0 WHEN 4 THEN 1 ELSE 2 END
                    LIMIT 1
                ) chosen
                ORDER BY o.tenant, chosen.integration_type, chosen.integration_id, o.role, o.date_of_creation NULLS LAST;
                DROP TABLE _old_role_grant;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reverse: resolve each grant's identity back to its current owning user, then restore the account-keyed shape.
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE _new_role_grant AS
                SELECT g.tenant, i.user_id, g.role, g.integration_type AS granted_via, g.granted_by, g.date_of_creation
                FROM "user".user_role_grant g
                JOIN "user".integration i
                  ON i.integration_type = g.integration_type AND i.integration_id = g.integration_id;
                DELETE FROM "user".user_role_grant;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_user_role_grant_integration_integration_type_integration_id",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropPrimaryKey(
                name: "PK_user_role_grant",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropIndex(
                name: "IX_user_role_grant_integration_type_integration_id",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropCheckConstraint(
                name: "CK_user_role_grant_integration_type_Enum",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.DropColumn(
                name: "integration_id",
                schema: "user",
                table: "user_role_grant");

            migrationBuilder.RenameColumn(
                name: "integration_type",
                schema: "user",
                table: "user_role_grant",
                newName: "granted_via");

            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                schema: "user",
                table: "user_role_grant",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddPrimaryKey(
                name: "PK_user_role_grant",
                schema: "user",
                table: "user_role_grant",
                columns: new[] { "tenant", "user_id", "role", "granted_via" });

            migrationBuilder.CreateIndex(
                name: "IX_user_role_grant_tenant_user_id",
                schema: "user",
                table: "user_role_grant",
                columns: new[] { "tenant", "user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_user_role_grant_user_id",
                schema: "user",
                table: "user_role_grant",
                column: "user_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_user_role_grant_granted_via_Enum",
                schema: "user",
                table: "user_role_grant",
                sql: "granted_via BETWEEN 0 AND 5");

            migrationBuilder.AddForeignKey(
                name: "FK_user_role_grant_user_user_id",
                schema: "user",
                table: "user_role_grant",
                column: "user_id",
                principalSchema: "user",
                principalTable: "user",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.Sql(
                """
                INSERT INTO "user".user_role_grant (tenant, user_id, role, granted_via, granted_by, date_of_creation)
                SELECT DISTINCT ON (tenant, user_id, role, granted_via)
                       tenant, user_id, role, granted_via, granted_by, date_of_creation
                FROM _new_role_grant
                ORDER BY tenant, user_id, role, granted_via, date_of_creation NULLS LAST;
                DROP TABLE _new_role_grant;
                """);
        }
    }
}