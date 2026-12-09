using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RoleGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_role_grant",
                schema: "user",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    granted_via = table.Column<int>(type: "integer", nullable: false),
                    granted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_role_grant", x => new { x.tenant, x.user_id, x.role, x.granted_via });
                    table.CheckConstraint("CK_user_role_grant_granted_via_Enum", "granted_via BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_user_role_grant_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_role_grant_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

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

            // Backfill: every existing effective role becomes one plain site grant
            // (granted_via = 0 = None; grantor/date unknown). Effective rows stay as-is.
            migrationBuilder.Sql(@"
                INSERT INTO ""user"".user_role_grant (tenant, user_id, role, granted_via, granted_by, date_of_creation)
                SELECT tenant, user_id, role, 0, NULL, NULL
                FROM ""user"".user_role_per_tenant
                ON CONFLICT DO NOTHING;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_role_grant",
                schema: "user");
        }
    }
}