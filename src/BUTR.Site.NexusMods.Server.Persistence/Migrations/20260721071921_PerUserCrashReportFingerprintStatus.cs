using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PerUserCrashReportFingerprintStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_crash_report_fingerprint_user_updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint");

            migrationBuilder.DropPrimaryKey(
                name: "PK_crash_report_fingerprint",
                schema: "crash_report",
                table: "crash_report_fingerprint");

            migrationBuilder.RenameColumn(
                name: "updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                newName: "user_id");

            migrationBuilder.RenameIndex(
                name: "IX_crash_report_fingerprint_updated_by",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                newName: "IX_crash_report_fingerprint_user_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_crash_report_fingerprint",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                columns: new[] { "tenant", "fingerprint", "user_id" });

            migrationBuilder.AddForeignKey(
                name: "FK_crash_report_fingerprint_user_user_id",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                column: "user_id",
                principalSchema: "user",
                principalTable: "user",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_crash_report_fingerprint_user_user_id",
                schema: "crash_report",
                table: "crash_report_fingerprint");

            migrationBuilder.DropPrimaryKey(
                name: "PK_crash_report_fingerprint",
                schema: "crash_report",
                table: "crash_report_fingerprint");

            migrationBuilder.RenameColumn(
                name: "user_id",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                newName: "updated_by");

            migrationBuilder.RenameIndex(
                name: "IX_crash_report_fingerprint_user_id",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                newName: "IX_crash_report_fingerprint_updated_by");

            migrationBuilder.AddPrimaryKey(
                name: "PK_crash_report_fingerprint",
                schema: "crash_report",
                table: "crash_report_fingerprint",
                columns: new[] { "tenant", "fingerprint" });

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
    }
}