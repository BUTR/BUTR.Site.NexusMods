using System.Buffers;
using System.Globalization;
using System.Text;

namespace BUTR.Site.NexusMods.Domain.Helpers;

// The username is embedded in the session token, which travels in a request header; its size must stay bounded.
public static class UsernameRules
{
    public const int MaxLength = 64;

    /// <summary>Null when the trimmed name is acceptable; otherwise a user-facing reason.</summary>
    public static string? GetError(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
            return "Username cannot be empty.";

        var trimmed = username.Trim();
        if (trimmed.Length > MaxLength)
            return $"Username cannot be longer than {MaxLength} characters.";

        if (ContainsDisallowed(trimmed))
            return "Username cannot contain control, direction-override or invisible characters.";

        return null;
    }

    /// <summary>Provider-supplied names are not typed by the user, so they are cleaned rather than rejected.</summary>
    public static string? Sanitize(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
            return null;

        var builder = new StringBuilder(username.Length);
        var span = username.AsSpan();
        while (!span.IsEmpty)
        {
            var status = Rune.DecodeFromUtf16(span, out var rune, out var consumed);
            if (status == OperationStatus.Done && !IsDisallowed(rune))
                builder.Append(span[..consumed]);
            span = span[consumed..];
        }

        var cleaned = Truncate(builder.ToString().Trim()).Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }

    /// <summary>Cuts to <see cref="MaxLength"/> without splitting a surrogate pair.</summary>
    public static string Truncate(string username)
    {
        if (username.Length <= MaxLength)
            return username;

        var length = char.IsHighSurrogate(username[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
        return username[..length];
    }

    private static bool ContainsDisallowed(string value)
    {
        var span = value.AsSpan();
        while (!span.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(span, out var rune, out var consumed) != OperationStatus.Done || IsDisallowed(rune))
                return true;
            span = span[consumed..];
        }
        return false;
    }

    // Format (Cf) covers the bidi embeddings/overrides/isolates/marks and the zero-width characters.
    private static bool IsDisallowed(Rune rune) => Rune.GetUnicodeCategory(rune) is
        UnicodeCategory.Control or
        UnicodeCategory.Format or
        UnicodeCategory.LineSeparator or
        UnicodeCategory.ParagraphSeparator;
}
