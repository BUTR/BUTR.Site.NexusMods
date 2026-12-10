using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.AppUser;

/// <summary>
/// Limits confirmation mail per user, whichever path requests it (address change or resend). Counts the outbox
/// requests, which outlive the window (<see cref="Shared.OutboxDelivery.Retention"/>).
/// </summary>
internal static class EmailConfirmationThrottle
{
    public static readonly Duration Cooldown = Duration.FromSeconds(60);
    public static readonly Duration Window = Duration.FromDays(1);
    public const int MaxPerWindow = 10;

    public static TooManyRequestsException? Check(IReadOnlyCollection<Instant> recentRequests, Instant now)
    {
        var inWindow = recentRequests.Where(x => x > now - Window).ToList();
        if (inWindow.Count == 0)
            return null;

        if (inWindow.Count >= MaxPerWindow)
        {
            var wait = inWindow.Min() + Window - now;
            return new TooManyRequestsException($"Too many confirmation emails were requested today. Try again in {Describe(wait)}.", wait.ToTimeSpan());
        }

        var sinceLatest = now - inWindow.Max();
        if (sinceLatest < Cooldown)
        {
            var wait = Cooldown - sinceLatest;
            return new TooManyRequestsException($"A confirmation email was sent recently. Try again in {Describe(wait)}.", wait.ToTimeSpan());
        }

        return null;
    }

    public static async Task EnsureCanSendAsync(IQueryContext context, AppUserId userId, Instant now, CancellationToken ct)
    {
        var since = now - Window;
        var recent = await context.Query<EmailConfirmationDeliveryEntity>()
            .Where(x => x.UserId == userId && x.CreatedAt > since)
            .Select(x => x.CreatedAt)
            .ToListAsync(ct);

        if (Check(recent, now) is { } rejection)
            throw rejection;
    }

    private static string Describe(Duration wait) => wait.TotalSeconds switch
    {
        <= 60 => $"{Math.Max(1, (int) Math.Ceiling(wait.TotalSeconds))} seconds",
        <= 3600 => $"{(int) Math.Ceiling(wait.TotalMinutes)} minutes",
        _ => $"{(int) Math.Ceiling(wait.TotalHours)} hours",
    };
}
