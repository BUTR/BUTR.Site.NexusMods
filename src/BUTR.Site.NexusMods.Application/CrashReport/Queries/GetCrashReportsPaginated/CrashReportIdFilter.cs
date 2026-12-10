using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;

/// <summary>
/// <c>ReportId==A14940</c> (or the report's full URL) selects the report with that public id. It is resolved through the
/// file id index rather than the filter DSL, which could only match the URL by suffix.
/// </summary>
internal static class CrashReportIdFilter
{
    private static readonly string[] Fields = ["ReportId"];

    public static (CrashReportFileId? FileId, string? Remaining, string? Error) Extract(string? filters)
    {
        if (string.IsNullOrWhiteSpace(filters))
            return (null, filters, null);

        CrashReportFileId? fileId = null;
        var leftover = new List<string>();
        foreach (var rawTerm in CrashReportModuleFilter.UnescapedComma.Split(filters))
        {
            if (string.IsNullOrWhiteSpace(rawTerm))
                continue;

            var (term, error) = CrashReportModuleFilter.TryParse(rawTerm.Trim(), Fields);
            if (error is not null)
                return (null, null, error);
            if (term is null)
            {
                leftover.Add(rawTerm);
                continue;
            }

            if (term.Value.Negated || term.Value.Match != CrashReportModuleFilter.Match.Element)
                return (null, null, "Filter 'ReportId' only supports '=='.");

            // Public ids are stored uppercase, so comparing the uppercased value keeps the lookup exact.
            var id = CrashReportFingerprint.PublicReportId(term.Value.Value).ToUpperInvariant();
            if (!CrashReportFileId.TryFrom(id, out var parsed))
                return (null, null, $"'{term.Value.Value}' is not a crash report id.");
            if (fileId is { } previous && previous != parsed)
                return (null, null, "Filter 'ReportId' can be given only once.");
            fileId = parsed;
        }

        return (fileId, leftover.Count > 0 ? string.Join(",", leftover) : null, null);
    }
}
