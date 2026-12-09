using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecomputeCrashReportFingerprints : Migration
    {
        private const int Slices = 16;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The fingerprint key changed (docs/crash-fingerprint.md). Old fingerprints, their groups and the group
            // statuses are dropped, not mapped; the reconciliation job computes the blanked fingerprints in C# and
            // rebuilds the groups.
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
