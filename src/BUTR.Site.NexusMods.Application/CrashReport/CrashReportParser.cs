using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Server.CrashReport.v13;
using BUTR.Site.NexusMods.Server.CrashReport.v14;

namespace BUTR.Site.NexusMods.Application.CrashReport;

internal static class CrashReportParser
{
    /// <summary>The parsers the server runs in process when no parsing service is configured; the service wires the same ones.</summary>
    public static readonly CrashReportParsers Parsers = new(CrashReportV14.ParseLegacyHtml, CrashReportV13.ParseJson, CrashReportV14.ParseJson);
}
