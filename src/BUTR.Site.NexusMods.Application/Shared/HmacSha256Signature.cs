using System;
using System.Security.Cryptography;
using System.Text;

namespace BUTR.Site.NexusMods.Application.Shared;

public static class HmacSha256Signature
{
    public const string Prefix = "sha256=";

    public static string Compute(string secret, ReadOnlySpan<byte> message)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), message);
        return Prefix + Convert.ToHexStringLower(hash);
    }

    public static bool Verify(string secret, ReadOnlySpan<byte> message, string? signatureHeader)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(signatureHeader))
            return false;
        if (!signatureHeader.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), message);

        byte[] provided;
        try
        {
            provided = Convert.FromHexString(signatureHeader.AsSpan(Prefix.Length));
        }
        catch (FormatException)
        {
            return false;
        }
        if (provided.Length != expected.Length)
            return false;

        return CryptographicOperations.FixedTimeEquals(expected, provided);
    }
}