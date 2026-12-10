using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddModLinkedModuleStaff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mod_linked_module_staff",
                schema: "mod",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    mod_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false, collation: "natural"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    date_of_creation = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mod_linked_module_staff",
                schema: "mod");
        }
    }
}