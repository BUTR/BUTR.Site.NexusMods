using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;

using System;

namespace BUTR.Site.NexusMods.Application.GitHub;

public static class GitHubWebhookSignature
{
    public const string HeaderName = "X-Hub-Signature-256";

    public static bool IsValid(string secret, ReadOnlySpan<byte> body, string? signatureHeader)
        => HmacSha256Signature.Verify(secret, body, signatureHeader);
}