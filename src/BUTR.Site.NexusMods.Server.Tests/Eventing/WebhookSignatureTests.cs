using BUTR.Site.NexusMods.Application.Eventing;

using System.Security.Cryptography;
using System.Text;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests.Eventing;

public sealed class WebhookSignatureTests
{
    private const string Secret = "supersecret-signing-key";
    private const long Timestamp = 1_700_000_000;
    private const string Body = """{"id":"abc","type":"crash_report.created"}""";

    [Fact]
    public void Compute_MatchesReferenceHmac()
    {
        var expected = "sha256=" + Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes($"{Timestamp}.{Body}")));

        Assert.Equal(expected, WebhookSignature.Compute(Secret, Timestamp, Body));
    }

    [Fact]
    public void Compute_IsDeterministic()
    {
        Assert.Equal(
            WebhookSignature.Compute(Secret, Timestamp, Body),
            WebhookSignature.Compute(Secret, Timestamp, Body));
    }

    [Fact]
    public void Compute_ChangesWhenBodyChanges()
    {
        Assert.NotEqual(
            WebhookSignature.Compute(Secret, Timestamp, Body),
            WebhookSignature.Compute(Secret, Timestamp, Body + " "));
    }

    [Fact]
    public void Compute_ChangesWhenTimestampChanges()
    {
        Assert.NotEqual(
            WebhookSignature.Compute(Secret, Timestamp, Body),
            WebhookSignature.Compute(Secret, Timestamp + 1, Body));
    }

    [Fact]
    public void Compute_ChangesWhenSecretChanges()
    {
        Assert.NotEqual(
            WebhookSignature.Compute(Secret, Timestamp, Body),
            WebhookSignature.Compute(Secret + "x", Timestamp, Body));
    }
}