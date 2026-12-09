using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Linq;
using System.Net;
using System.Text;

namespace BUTR.Site.NexusMods.Domain.Helpers;

/// <summary>
/// The crash report group key: the innermost exception type plus the first <see cref="FrameCount"/> frames of the
/// innermost exception, each reduced to its bare method name. Computed from the stored exception text so that ingest
/// and recompute share this one implementation across every report format. See docs/crash-fingerprint.md.
/// </summary>
public static class CrashReportFingerprint
{
    public const int FrameCount = 5;

    private const string InnerExceptionMarker = "Inner Exception information";

    public static string Compute(ExceptionTypeId innermostExceptionTypeId, string? exceptionText)
    {
        var parts = new List<string>(FrameCount + 1) { (string) innermostExceptionTypeId };
        parts.AddRange(InnermostFrames(exceptionText ?? string.Empty).Take(FrameCount));

        var hash = XxHash64.HashToUInt64(Encoding.UTF8.GetBytes(string.Join('\n', parts)));
        return CrockfordBase32.Encode(hash);
    }

    /// <summary>The normalised frames of the innermost exception, which the stored text lists last.</summary>
    public static IEnumerable<string> InnermostFrames(string exceptionText)
    {
        var markerIndex = exceptionText.LastIndexOf(InnerExceptionMarker, StringComparison.Ordinal);
        var innermost = markerIndex < 0 ? exceptionText : exceptionText[(markerIndex + InnerExceptionMarker.Length)..];

        return innermost
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.StartsWith("at ", StringComparison.Ordinal))
            .Select(NormaliseFrame)
            .Where(f => f.Length > 0);
    }

    /// <summary>
    /// <c>at void Ns.Type&lt;T&gt;.Method_Patch1(Arg a) in file.cs:line 5</c> becomes <c>Ns.Type.Method</c>: parameters,
    /// file suffix, generic arguments (and legacy HTML tags), the Harmony patch suffix and the return type are dropped.
    /// </summary>
    public static string NormaliseFrame(string line)
    {
        var parenIndex = line.IndexOf('(');
        // Legacy HTML reports can store compiler-generated names escaped, as &lt;Method&gt;b__0.
        var head = WebUtility.HtmlDecode(parenIndex < 0 ? line : line[..parenIndex]);

        var withoutGenerics = new StringBuilder(head.Length);
        var depth = 0;
        foreach (var c in head)
        {
            if (c == '<') depth++;
            else if (c == '>' && depth > 0) depth--;
            else if (depth == 0) withoutGenerics.Append(c);
        }

        var text = withoutGenerics.ToString().TrimEnd();
        return StripPatchSuffix(text[(text.LastIndexOf(' ') + 1)..]);
    }

    private static string StripPatchSuffix(string name)
    {
        var end = name.Length;
        while (end > 0 && char.IsAsciiDigit(name[end - 1]))
            end--;
        return end < name.Length && name.AsSpan(0, end).EndsWith("_Patch", StringComparison.Ordinal)
            ? name[..(end - "_Patch".Length)]
            : name;
    }
}
