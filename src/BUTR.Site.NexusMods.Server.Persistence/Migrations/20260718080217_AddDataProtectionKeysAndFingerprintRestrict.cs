using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDataProtectionKeysAndFingerprintRestrict : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_crash_report_fingerprint_user_updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint");

            migrationBuilder.CreateTable(
                name: "DataProtectionKeys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FriendlyName = table.Column<string>(type: "text", nullable: true),
                    Xml = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
                });

            migrationBuilder.AddForeignKey(
                name: "FK_crash_report_fingerprint_user_updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                column: "updated_by",
                principalSchema: "user",
                principalTable: "user",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_crash_report_fingerprint_user_updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint");

            migrationBuilder.DropTable(
                name: "DataProtectionKeys");

            migrationBuilder.AddForeignKey(
                name: "FK_crash_report_fingerprint_user_updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                column: "updated_by",
                principalSchema: "user",
                principalTable: "user",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}