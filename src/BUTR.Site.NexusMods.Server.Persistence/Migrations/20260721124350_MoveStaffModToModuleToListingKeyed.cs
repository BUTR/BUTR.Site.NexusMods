using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoveStaffModToModuleToListingKeyed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Staff mod↔module links move from the aggregate-keyed mod_linked_module_staff onto the
            // listing-keyed mod_linked_module (link_type = 1 = ByStaff), carrying who/when provenance.
            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                schema: "mod",
                table: "mod_linked_module",
                type: "uuid",
                nullable: true);

            // Explode each aggregate staff link into one ByStaff row per listing of that mod. Staff
            // links on a mod that has no listings have nowhere to attach and are dropped.
            migrationBuilder.Sql(
                """
                INSERT INTO mod.mod_linked_module (tenant, mod_provider_type, mod_id, module_id, link_type, date_of_creation, created_by)
                SELECT s.tenant, l.mod_provider_type, l.provider_mod_id, s.module_id, 1, s.date_of_creation, s.created_by
                FROM mod.mod_linked_module_staff s
                JOIN mod.mod_listing l ON l.tenant = s.tenant AND l.mod_id = s.mod_id
                ON CONFLICT (tenant, mod_provider_type, mod_id, module_id, link_type) DO NOTHING;
                """);

            migrationBuilder.DropTable(
                name: "mod_linked_module_staff",
                schema: "mod");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mod_linked_module_staff",
                schema: "mod",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    mod_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false, collation: "natural"),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mod_linked_module_staff", x => new { x.tenant, x.mod_id, x.module_id });
                    table.ForeignKey(
                        name: "FK_mod_linked_module_staff_mod_tenant_mod_id",
                        columns: x => new { x.tenant, x.mod_id },
                        principalSchema: "mod",
                        principalTable: "mod",
                        principalColumns: new[] { "tenant", "mod_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_mod_linked_module_staff_module_tenant_module_id",
                        columns: x => new { x.tenant, x.module_id },
                        principalSchema: "module",
                        principalTable: "module",
                        principalColumns: new[] { "tenant", "module_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_mod_linked_module_staff_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_mod_linked_module_staff_tenant_module_id",
                schema: "mod",
                table: "mod_linked_module_staff",
                columns: new[] { "tenant", "module_id" });

            // Best-effort rebuild of aggregate rows from the listing-keyed ByStaff rows: collapse the
            // per-listing rows of each mod back to one (tenant, mod_id, module_id) staff row.
            migrationBuilder.Sql(
                """
                INSERT INTO mod.mod_linked_module_staff (tenant, mod_id, module_id, date_of_creation, created_by)
                SELECT DISTINCT ON (m.tenant, l.mod_id, m.module_id)
                       m.tenant, l.mod_id, m.module_id, m.date_of_creation, m.created_by
                FROM mod.mod_linked_module m
                JOIN mod.mod_listing l ON l.tenant = m.tenant AND l.mod_provider_type = m.mod_provider_type AND l.provider_mod_id = m.mod_id
                WHERE m.link_type = 1 AND m.created_by IS NOT NULL AND l.mod_id IS NOT NULL
                ORDER BY m.tenant, l.mod_id, m.module_id, m.date_of_creation;
                """);

            // Remove the migrated ByStaff rows so they are not double-counted after rollback.
            migrationBuilder.Sql("DELETE FROM mod.mod_linked_module WHERE link_type = 1;");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "mod",
                table: "mod_linked_module");
        }
    }
}