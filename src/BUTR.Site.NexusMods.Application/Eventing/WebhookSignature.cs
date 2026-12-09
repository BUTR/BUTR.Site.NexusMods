using BUTR.Site.NexusMods.Application.Shared;

using System.Text;

namespace BUTR.Site.NexusMods.Application.Eventing;

public static class WebhookSignature
{
    public const string SignaturePrefix = HmacSha256Signature.Prefix;

    public static string Compute(string secret, long timestampUnixSeconds, string body)
        => HmacSha256Signature.Compute(secret, Encoding.UTF8.GetBytes($"{timestampUnixSeconds}.{body}"));
}