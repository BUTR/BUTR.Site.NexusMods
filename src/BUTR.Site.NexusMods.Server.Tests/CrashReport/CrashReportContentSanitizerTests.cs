using BUTR.Site.NexusMods.Parsing.CrashReports;

using System.Text;
using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportContentSanitizerTests
{
    private static string RemoveNul(string content) => Encoding.UTF8.GetString(CrashReportContent.RemoveNul(Encoding.UTF8.GetBytes(content)).Span);

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a\0b", "ab")]
    [InlineData(@"{""e"":""a\u0000b""}", @"{""e"":""ab""}")]
    [InlineData(@"{""e"":""a\U0000b""}", @"{""e"":""ab""}")]
    [InlineData(@"{""e"":""a\\u0000b""}", @"{""e"":""a\\u0000b""}")]
    [InlineData(@"{""e"":""a\\\u0000b""}", @"{""e"":""a\\b""}")]
    [InlineData(@"{""e"":""a\u00001""}", @"{""e"":""a1""}")]
    [InlineData("\\\0u0000", "")]
    public void RemoveNul_StripsLiteralAndEscapedNul(string input, string expected)
    {
        Assert.Equal(expected, RemoveNul(input));
    }

    // The server's check of a worker's manifest agrees with what the clean-up removes.
    [Theory]
    [InlineData(@"{""e"":""a\u0000b""}", true)]
    [InlineData(@"{""e"":""a\U0000b""}", true)]
    [InlineData(@"{""e"":""a\\u0000b""}", false)]
    [InlineData(@"{""e"":""a\\\u0000b""}", true)]
    [InlineData(@"{""e"":""a\\\\u0000b""}", false)]
    [InlineData(@"{""e"":""a\u0001b""}", false)]
    [InlineData(@"{""e"":""a\u000""}", false)]
    [InlineData(@"\u0000", true)]
    [InlineData(@"{""e"":""\\""}", false)]
    [InlineData("plain", false)]
    public void HasJsonNulEscape_MatchesTheCleanUp(string json, bool expected)
    {
        Assert.Equal(expected, CrashReportContent.HasJsonNulEscape(Encoding.UTF8.GetBytes(json)));
        Assert.Equal(expected, RemoveNul(json) != json);
    }

    [Fact]
    public void RemoveNul_WithNothingToRemove_ReturnsTheContentUncopied()
    {
        var content = new ReadOnlyMemory<byte>(Encoding.UTF8.GetBytes(@"{""e"":""a\\u0000b""}"));

        Assert.True(CrashReportContent.RemoveNul(content).Equals(content));
    }

    // The byte clean-up against the regex over text it replaced, on inputs made of the characters that matter.
    [Fact]
    public void RemoveNul_MatchesTheTextCleanUp()
    {
        var escape = new Regex(@"(?<!\\)((?:\\\\)*)\\u0000", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        string Reference(string content) => escape.Replace(content.Replace("\0", string.Empty, StringComparison.Ordinal), "$1");

        var alphabet = new[] { "\\", "\\", "u", "U", "0", "0000", "\0", "a", "é" };
        var random = new Random(1234);
        for (var i = 0; i < 20000; i++)
        {
            var input = new StringBuilder();
            for (var length = random.Next(1, 24); length > 0; length--)
                input.Append(alphabet[random.Next(alphabet.Length)]);

            Assert.Equal(Reference(input.ToString()), RemoveNul(input.ToString()));
        }
    }

    [Fact]
    public void ToValidUtf8_ReplacesInvalidSequencesAsDecodingWould()
    {
        var valid = new ReadOnlyMemory<byte>(Encoding.UTF8.GetBytes("ünïcödé"));
        var invalid = new byte[] { (byte) 'a', 0xC3, 0x00, 0xA9, 0xFF, (byte) 'b' };

        Assert.True(CrashReportContent.ToValidUtf8(valid).Equals(valid));
        Assert.Equal(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(invalid)), CrashReportContent.ToValidUtf8(invalid).ToArray());
    }
}
