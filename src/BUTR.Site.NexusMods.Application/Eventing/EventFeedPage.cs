using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Eventing;

/// <summary>One page of the event feed the user may see, oldest first, shared by the REST feed and the MCP triage feed.</summary>
internal static class EventFeedPage
{
    public sealed record Row(EventId EventId, string Type, TenantId TenantId, Instant OccurredAt, string Payload);

    /// <param name="CursorFound">False when <c>since</c> names no stored event; the page then starts from <c>sinceTime</c> or the beginning.</param>
    public sealed record Page(IReadOnlyList<Row> Events, bool HasMore, bool CursorFound);

    /// <param name="since">Exclusive: the page starts after this event. Wins over <paramref name="sinceTime"/>.</param>
    /// <param name="sinceTime">Inclusive: the page starts at events that occurred at or after it.</param>
    public static async Task<Page> LoadAsync(
        IUnitOfRead unitOfRead, AppUserId userId, bool isStaff,
        EventId? since, Instant? sinceTime, int limit, string? moduleId, CancellationToken ct)
    {
        var q = unitOfRead.Query<EventLogEntity>();

        Instant? cursorInstant = null;
        if (since is { } cursor)
        {
            cursorInstant = await unitOfRead.Query<EventLogEntity>()
                .Where(x => x.EventId == cursor)
                .Select(x => (Instant?) x.OccurredAt)
                .FirstOrDefaultAsync(ct);
            if (cursorInstant is { } ci)
                q = q.Where(x => x.OccurredAt >= ci);
        }

        if (cursorInstant is null && sinceTime is { } st)
            q = q.Where(x => x.OccurredAt >= st);

        if (!string.IsNullOrWhiteSpace(moduleId))
            q = q.Where(x => x.ModuleIds.Contains(moduleId));

        var visible = await UserModAccess.LoadEventVisibilityFilterAsync(unitOfRead, userId, isStaff, ct);
        q = q.Where(visible);

        const int tieBuffer = 16;
        var candidates = await q
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.EventId)
            .Take(limit + 1 + tieBuffer)
            .Select(x => new Row(x.EventId, x.Type, x.TenantId, x.OccurredAt, x.Payload))
            .ToListAsync(ct);

        var page = candidates
            .Where(x => IsAfterCursor(x.OccurredAt, x.EventId, cursorInstant, since))
            .Take(limit + 1)
            .ToList();
        var hasMore = page.Count > limit;
        if (hasMore)
            page.RemoveAt(page.Count - 1);

        return new Page(page, hasMore, since is null || cursorInstant is not null);
    }

    private static bool IsAfterCursor(Instant occurredAt, EventId eventId, Instant? cursorInstant, EventId? cursor)
    {
        if (cursorInstant is not { } ci || cursor is not { } c)
            return true;
        if (occurredAt > ci) return true;
        if (occurredAt < ci) return false;
        return eventId.Value.CompareTo(c.Value) > 0;
    }
}
