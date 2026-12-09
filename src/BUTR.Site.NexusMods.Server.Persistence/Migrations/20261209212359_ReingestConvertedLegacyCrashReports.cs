using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BUTR.Site.NexusMods.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReingestConvertedLegacyCrashReports : Migration
    {
        // Legacy reports (version 12 and older) ingested since 2026-11-24 from the crash reporter's re-rendered HTML, which
        // the legacy parser reads no call stack (and only one module) from. 25 rows on 2026-12-09.
        private const string Broken = """
            s.version <= 12 AND s.date_of_creation >= '2026-11-24' AND s.exception ~ 'CallStack:\s*$'
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ingest skips reports it already has, so the broken ones are removed for the manual CrashReportAllProcessorJob
            // to ingest again from the crash reporter's JSON. Their files, modules and metadata cascade from crash_report;
            // the search row has no foreign key to it. The reconciliation job heals the group rollup.
            migrationBuilder.Sql($"""
                DELETE FROM crash_report.crash_report c
                USING crash_report.crash_report_search s
                WHERE c.tenant = s.tenant AND c.id = s.id AND {Broken};
                """);
            migrationBuilder.Sql($"""
                DELETE FROM crash_report.crash_report_search s
                WHERE {Broken};
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
