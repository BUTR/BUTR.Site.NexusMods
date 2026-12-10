using Microsoft.EntityFrameworkCore.Migrations;

using NodaTime;

using System;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrashReportFingerprintStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crash_report_fingerprint",
                schema: "crash_report",
                columns: table => new
                {
                    tenant = table.Column<byte>(type: "smallint", nullable: false),
                    fingerprint = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    comment = table.Column<string>(type: "text", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: false),
                    date_of_update = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crash_report_fingerprint", x => new { x.tenant, x.fingerprint });
                    table.CheckConstraint("CK_crash_report_fingerprint_status_Enum", "status BETWEEN 1 AND 6");
                    table.ForeignKey(
                        name: "FK_crash_report_fingerprint_tenant_tenant",
                        column: x => x.tenant,
                        principalSchema: "tenant",
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crash_report_fingerprint_user_updated_by",
                        column: x => x.updated_by,
                        principalSchema: "user",
                        principalTable: "user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_crash_report_fingerprint_updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                column: "updated_by");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crash_report_fingerprint",
                schema: "crash_report");
        }
    }
}