using BUTR.Site.NexusMods.Parsing.Contracts;

namespace BUTR.Site.NexusMods.Parsing.CrashReports;

/// <summary>Parses one report from valid UTF-8 without NUL. Cancellation is thrown; anything else is the report's failure.</summary>
public delegate CrashReportParseResponse CrashReportParse(byte version, ReadOnlyMemory<byte> utf8, CancellationToken ct);

/// <summary>
/// The per-version parsers. Each lives in an ILRepack-merged assembly with its own copy of BUTR.CrashReport
/// (<c>Server.CrashReport.v13</c>, <c>Server.CrashReport.v14</c>) that references this one for the contract, so the
/// hosts pass them in.
/// </summary>
public sealed record CrashReportParsers(CrashReportParse LegacyHtml, CrashReportParse V13Json, CrashReportParse V14Json);

/// <summary>
/// Parses one untrusted crash report: the size cap, the NUL clean-up and the choice of parser by version. The same code
/// runs in the parsing service and, without one, in the server.
/// </summary>
public static class CrashReportReader
{
    /// <summary>12 and older are HTML, 13 and 14 JSON.</summary>
    public static bool IsHandled(byte version) => version <= 14;

    /// <summary>The content is UTF-8 as downloaded or posted; it is not modified. Throws only when <paramref name="ct"/> is cancelled.</summary>
    public static CrashReportParseResponse Read(CrashReportParsers parsers, byte version, ReadOnlyMemory<byte> content, CancellationToken ct)
    {
        if (content.Length > CrashReportContent.MaxLength)
            return CrashReportParseResponse.Failed($"The report is larger than {CrashReportContent.MaxLength} bytes.");
        if (!IsHandled(version))
            return CrashReportParseResponse.UnhandledVersion();

        ct.ThrowIfCancellationRequested();
        content = CrashReportContent.RemoveNul(CrashReportContent.ToValidUtf8(content));
        var parse = version switch
        {
            <= 12 => parsers.LegacyHtml,
            13 => parsers.V13Json,
            _ => parsers.V14Json,
        };

        try
        {
            return parse(version, content, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            return CrashReportParseResponse.Failed(ParseErrors.From(e));
        }
    }
}
