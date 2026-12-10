using System.Text;
using System.Text.Unicode;

namespace BUTR.Site.NexusMods.Parsing.CrashReports;

/// <summary>Limits and clean-up of raw crash report content, applied before any parser sees it. Content stays UTF-8 throughout.</summary>
public static class CrashReportContent
{
    /// <summary>Largest report read, whether downloaded for ingest or posted for diagnostics: 8 MiB of UTF-8.</summary>
    public const int MaxLength = 8 * 1024 * 1024;

    /// <summary>
    /// The content as valid UTF-8: unchanged when it already is, otherwise with each invalid sequence replaced by U+FFFD,
    /// as decoding it into a string would.
    /// </summary>
    public static ReadOnlyMemory<byte> ToValidUtf8(ReadOnlyMemory<byte> content) =>
        Utf8.IsValid(content.Span) ? content : Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(content.Span));

    /// <summary>
    /// Postgres rejects NUL in <c>text</c> and <c>jsonb</c>, so it is removed from valid UTF-8 report content before
    /// parsing, both as a literal character and as a JSON <c>\u0000</c> escape. Copies only when there is one.
    /// </summary>
    public static ReadOnlyMemory<byte> RemoveNul(ReadOnlyMemory<byte> content)
    {
        var span = content.Span;
        if (span.IndexOf((byte) 0) < 0 && !HasJsonNulEscape(span))
            return content;

        var buffer = span.ToArray();
        var length = RemoveNulEscapes(buffer.AsSpan(0, RemoveNulBytes(buffer)));
        return buffer.AsMemory(0, length);
    }

    /// <summary>UTF-8 JSON that decodes to a NUL character somewhere: an odd run of backslashes before <c>u0000</c>.</summary>
    public static bool HasJsonNulEscape(ReadOnlySpan<byte> json)
    {
        var at = json.IndexOf((byte) '\\');
        while (at >= 0)
        {
            var run = BackslashRun(json[at..]);
            if (run % 2 == 1 && IsNulEscapeTail(json[(at + run)..]))
                return true;

            var next = json[(at + run)..].IndexOf((byte) '\\');
            at = next < 0 ? -1 : at + run + next;
        }
        return false;
    }

    // In valid UTF-8 a zero byte is only ever U+0000.
    private static int RemoveNulBytes(Span<byte> content)
    {
        var written = 0;
        foreach (var b in content)
        {
            if (b != 0)
                content[written++] = b;
        }
        return written;
    }

    // One pass over the original, as a regex replacement would: an escaped backslash (\\u0000) is literal text, so of a
    // backslash run before u0000 only an odd one ends in an escape, and only that last backslash and u0000 go.
    private static int RemoveNulEscapes(Span<byte> content)
    {
        var read = 0;
        var written = 0;
        while (read < content.Length)
        {
            if (content[read] != (byte) '\\')
            {
                content[written++] = content[read++];
                continue;
            }

            var run = BackslashRun(content[read..]);
            var isEscape = run % 2 == 1 && IsNulEscapeTail(content[(read + run)..]);
            var kept = isEscape ? run - 1 : run;
            content.Slice(read, kept).CopyTo(content[written..]);
            written += kept;
            read += isEscape ? run + 5 : run;
        }
        return written;
    }

    private static int BackslashRun(ReadOnlySpan<byte> content)
    {
        var run = 0;
        while (run < content.Length && content[run] == (byte) '\\')
            run++;
        return run;
    }

    private static bool IsNulEscapeTail(ReadOnlySpan<byte> rest) =>
        rest.Length >= 5 && (rest[0] | 0x20) == (byte) 'u' && rest[1..5].SequenceEqual("0000"u8);
}
