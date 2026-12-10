using BUTR.Site.NexusMods.Application.GitHub;

using System.Security.Cryptography;
using System.Text;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests.GitHub;

public sealed class GitHubWebhookSignatureTests
{
    private const string Secret = "supersecret-webhook-key";
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("""{"action":"closed","pull_request":{"merged":true}}""");

    private static string Sign(string secret, byte[] body) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body));

    [Fact]
    public void IsValid_TrueForCorrectSignature()
    {
        Assert.True(GitHubWebhookSignature.IsValid(Secret, Body, Sign(Secret, Body)));
    }

    [Fact]
    public void IsValid_IsCaseInsensitiveOnPrefix()
    {
        var header = Sign(Secret, Body).Replace("sha256=", "SHA256=");
        Assert.True(GitHubWebhookSignature.IsValid(Secret, Body, header));
    }

    [Fact]
    public void IsValid_FalseForWrongSecret()
    {
        Assert.False(GitHubWebhookSignature.IsValid(Secret, Body, Sign("different-secret", Body)));
    }

    [Fact]
    public void IsValid_FalseForTamperedBody()
    {
        var signature = Sign(Secret, Body);
        var tampered = Encoding.UTF8.GetBytes("""{"action":"closed","pull_request":{"merged":false}}""");
        Assert.False(GitHubWebhookSignature.IsValid(Secret, tampered, signature));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("deadbeef")]                 // no sha256= prefix
    [InlineData("sha256=not-hex")]           // malformed hex
    [InlineData("sha256=abcd")]              // right prefix, wrong length
    public void IsValid_FalseForMissingOrMalformedHeader(string? header)
    {
        Assert.False(GitHubWebhookSignature.IsValid(Secret, Body, header));
    }

    [Fact]
    public void IsValid_FalseForEmptySecret()
    {
        Assert.False(GitHubWebhookSignature.IsValid("", Body, Sign(Secret, Body)));
    }
}