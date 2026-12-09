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

    // Patching infrastructure: when the innermost exception stops in here, the patching mod is further out.
    private static readonly string[] PatchingLibraryPrefixes = ["HarmonyLib.", "MonoMod."];

    // Runtime frames name neither the patching mod nor the patch target, so they neither block nor fill the appended frame.
    private static readonly string[] RuntimePrefixes = ["System.", "Microsoft."];

    /// <param name="url">The report's public URL; a report without frames is keyed by the public id at its end.</param>
    public static string Compute(ExceptionTypeId innermostExceptionTypeId, string? exceptionText, string url)
    {
        var frames = KeyFrames(exceptionText ?? string.Empty).ToList();
        var parts = new List<string>(frames.Count + 1) { (string) innermostExceptionTypeId };
        if (frames.Count > 0)
            parts.AddRange(frames);
        else
            parts.Add($"report:{PublicReportId(url)}");

        var hash = XxHash64.HashToUInt64(Encoding.UTF8.GetBytes(string.Join('\n', parts)));
        return CrockfordBase32.Encode(hash);
    }

    /// <summary>
    /// The first <see cref="FrameCount"/> normalised frames of the innermost exception. When they include a patching
    /// library frame and are otherwise only runtime frames, the first frame of the enclosing exceptions (innermost first)
    /// that is neither is appended.
    /// </summary>
    public static IEnumerable<string> KeyFrames(string exceptionText)
    {
        // Outermost first, as the stored text lists them.
        var exceptions = exceptionText.Split(InnerExceptionMarker);
        var innermost = Frames(exceptions[^1]).Take(FrameCount).ToList();
        if (!innermost.Any(IsPatchingLibraryFrame) || innermost.Any(f => !IsPatchingLibraryFrame(f) && !IsRuntimeFrame(f)))
            return innermost;

        var enclosing = Enumerable.Reverse(exceptions[..^1])
            .SelectMany(Frames)
            .FirstOrDefault(f => !IsPatchingLibraryFrame(f) && !IsRuntimeFrame(f));
        return enclosing is null ? innermost : innermost.Append(enclosing);
    }

    private static IEnumerable<string> Frames(string exception) => exception
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(l => l.StartsWith("at ", StringComparison.Ordinal))
        .Select(NormaliseFrame)
        .Where(f => f.Length > 0);

    private static bool IsPatchingLibraryFrame(string frame) =>
        PatchingLibraryPrefixes.Any(p => frame.StartsWith(p, StringComparison.Ordinal));

    private static bool IsRuntimeFrame(string frame) =>
        RuntimePrefixes.Any(p => frame.StartsWith(p, StringComparison.Ordinal));

    /// <summary>The id at the end of the report's public URL.</summary>
    public static string PublicReportId(string url)
    {
        var path = url.AsSpan().TrimEnd('/');
        return path[(path.LastIndexOf('/') + 1)..].ToString();
    }

    /// <summary>
    /// <c>at void Ns.Type&lt;T&gt;.Method_Patch1(Arg a) in file.cs:line 5</c> becomes <c>Ns.Type.Method</c>: parameters,
    /// file suffix, generic arguments (and legacy HTML tags), the Harmony patch suffix and the return type are dropped.
    /// A compiler-generated name keeps its bracketed part and kind letter without the ordinal: <c>&lt;Method&gt;b__12_0</c>
    /// becomes <c>&lt;method&gt;b</c>.
    /// </summary>
    public static string NormaliseFrame(string line)
    {
        var parenIndex = line.IndexOf('(');
        // Legacy HTML reports can store compiler-generated names escaped, as &lt;Method&gt;b__0.
        var head = WebUtility.HtmlDecode(parenIndex < 0 ? line : line[..parenIndex]);

        var text = NormaliseNames(head).TrimEnd();
        return StripPatchSuffix(text[(text.LastIndexOf(' ') + 1)..]);
    }

    private static string NormaliseNames(string head)
    {
        var name = new StringBuilder(head.Length);
        for (var i = 0; i < head.Length; i++)
        {
            if (head[i] != '<')
            {
                name.Append(head[i]);
                continue;
            }

            var close = MatchingClose(head, i);
            if (close < 0) break;

            if (i > 0 && head[i - 1] is not ('.' or '+' or ' '))
            {
                // Generic arguments, or a legacy HTML tag.
                i = close;
                continue;
            }

            // Nested segments (<<Method>b__0>d) are normalised too; lowercased because the legacy HTML parser
            // lowercased these as tags.
            name.Append('<').Append(NormaliseNames(head[(i + 1)..close]).ToLowerInvariant()).Append('>');
            var next = close + 1;
            if (next < head.Length && char.IsAsciiLetter(head[next]))
                name.Append(head[next++]);
            while (next < head.Length && head[next] is not ('.' or '+' or ' '))
                next++;
            i = next - 1;
        }

        return name.ToString();
    }

    private static int MatchingClose(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '<') depth++;
            else if (text[i] == '>' && --depth == 0) return i;
        }
        return -1;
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
