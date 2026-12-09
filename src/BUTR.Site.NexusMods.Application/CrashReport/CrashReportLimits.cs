using BUTR.Site.NexusMods.Parsing.CrashReports;

namespace BUTR.Site.NexusMods.Application.CrashReport;

public static class CrashReportLimits
{
    /// <summary>Largest crash report body read, whether downloaded for ingest or posted for diagnostics.</summary>
    public const long MaxContentLength = CrashReportContent.MaxLength;
}
