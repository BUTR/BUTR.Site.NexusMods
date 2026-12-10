using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResetCrashReportFingerprints : Migration
    {
        private const int Slices = 16;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The key changed again after RecomputeCrashReportFingerprints was applied (frameless reports, patching-library
            // frames, compiler-generated names). Rows fingerprinted since then hold the old value; blank them and their
            // groups and statuses so the reconciliation job recomputes them. A no-op when nothing was filled in between.
            migrationBuilder.Sql("DELETE FROM crash_report.crash_report_fingerprint;");
            migrationBuilder.Sql("DELETE FROM crash_report.crash_report_group_search;");

            // Sliced so no single statement risks the 30s Npgsql command timeout.
            for (var slice = 0; slice < Slices; slice++)
            {
                migrationBuilder.Sql($"""
                    UPDATE crash_report.crash_report_search
                    SET fingerprint = ''
                    WHERE fingerprint <> '' AND (hashtext(fingerprint) & {Slices - 1}) = {slice};
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
