using System;
using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace BUTR.Site.NexusMods.Application.Eventing;

public static class ApiKeyToken
{
    private const string RawPrefix = "butr_";
    private const int PrefixBodyLength = 12;
    public const int PrefixLength = 5 + PrefixBodyLength;

    public readonly record struct GeneratedApiKey(string RawKey, string Prefix, string Hash);

    public static GeneratedApiKey Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var raw = RawPrefix + Base64Url.EncodeToString(bytes);
        return new GeneratedApiKey(raw, raw[..PrefixLength], Hash(raw));
    }

    public static bool TryParse(string? rawKey, [NotNullWhen(true)] out string? prefix)
    {
        prefix = null;
        if (string.IsNullOrEmpty(rawKey) || rawKey.Length <= PrefixLength || !rawKey.StartsWith(RawPrefix, StringComparison.Ordinal))
            return false;
        prefix = rawKey[..PrefixLength];
        return true;
    }

    public static string Hash(string rawKey) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawKey)));

    public static bool HashEquals(string rawKey, string expectedHash) =>
        CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(Hash(rawKey)),
            System.Text.Encoding.UTF8.GetBytes(expectedHash));
}