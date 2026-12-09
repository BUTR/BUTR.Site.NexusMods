using BUTR.Site.NexusMods.Application.AppUser;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.AppUser;

/// <summary>
/// Confirmation mail goes to an address the caller chooses, so each account may trigger at most one per minute and
/// a bounded number per day, through either the resend endpoint or an address change.
/// </summary>
public sealed class EmailConfirmationThrottleTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 6, 1, 12, 0);

    [Fact]
    public void NoRecentRequest_IsAllowed()
    {
        Assert.Null(EmailConfirmationThrottle.Check(Array.Empty<Instant>(), Now));
        Assert.Null(EmailConfirmationThrottle.Check(new[] { Now - Duration.FromDays(2) }, Now));
    }

    [Fact]
    public void WithinCooldown_IsRejectedWithTheRemainingWait()
    {
        var rejection = EmailConfirmationThrottle.Check(new[] { Now - Duration.FromSeconds(20) }, Now);

        Assert.NotNull(rejection);
        Assert.Equal(TimeSpan.FromSeconds(40), rejection.RetryAfter);
        Assert.Contains("40 seconds", rejection.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AfterCooldown_IsAllowed()
    {
        Assert.Null(EmailConfirmationThrottle.Check(new[] { Now - Duration.FromSeconds(61) }, Now));
    }

    [Fact]
    public void DailyCap_IsEnforced()
    {
        var requests = Enumerable.Range(1, EmailConfirmationThrottle.MaxPerWindow)
            .Select(i => Now - Duration.FromMinutes(i * 10))
            .ToArray();

        var rejection = EmailConfirmationThrottle.Check(requests, Now);

        Assert.NotNull(rejection);
        var oldest = requests.Min();
        Assert.Equal((oldest + Duration.FromDays(1) - Now).ToTimeSpan(), rejection.RetryAfter);
    }

    [Fact]
    public void BelowDailyCap_OutsideCooldown_IsAllowed()
    {
        var requests = Enumerable.Range(1, EmailConfirmationThrottle.MaxPerWindow - 1)
            .Select(i => Now - Duration.FromMinutes(i * 10))
            .ToArray();

        Assert.Null(EmailConfirmationThrottle.Check(requests, Now));
    }
}
