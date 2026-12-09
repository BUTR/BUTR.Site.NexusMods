using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using NodaTime;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetEventsSince;

internal sealed class GetEventsSinceQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetEventsSinceQuery, EventsPageModel>
{
    public async ValueTask<Result<EventsPageModel?>> Handle(GetEventsSinceQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);
        var limit = Math.Clamp(query.Limit, 1, GetEventsSinceQuery.MaxLimit);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var q = unitOfRead.Query<EventLogEntity>();

        Instant? cursorInstant = null;
        if (query.Since is { } cursor)
        {
            cursorInstant = await unitOfRead.Query<EventLogEntity>()
                .Where(x => x.EventId == cursor)
                .Select(x => (Instant?) x.OccurredAt)
                .FirstOrDefaultAsync(ct);
            if (cursorInstant is { } ci)
                q = q.Where(x => x.OccurredAt >= ci);
        }

        if (!string.IsNullOrWhiteSpace(query.ModuleId))
        {
            var moduleId = query.ModuleId;
            q = q.Where(x => x.ModuleIds.Contains(moduleId));
        }

        var visible = await UserModAccess.LoadEventVisibilityFilterAsync(unitOfRead, userId, role.IsStaff(), ct);
        q = q.Where(visible);

        const int tieBuffer = 16;
        var candidates = await q
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.EventId)
            .Take(limit + 1 + tieBuffer)
            .Select(x => new { x.EventId, x.Type, x.TenantId, x.OccurredAt, x.Payload })
            .ToListAsync(ct);

        IEnumerable<EventModel> ordered = candidates
            .Where(x => IsAfterCursor(x.OccurredAt, x.EventId, cursorInstant, query.Since))
            .Select(x => new EventModel
            {
                Id = x.EventId,
                Type = x.Type,
                Tenant = x.TenantId,
                OccurredAt = x.OccurredAt,
                Data = JsonSerializer.Deserialize<JsonElement>(x.Payload),
            });

        var page = ordered.Take(limit + 1).ToList();
        var hasMore = page.Count > limit;
        var events = hasMore ? page.Take(limit).ToList() : page;

        return new EventsPageModel
        {
            Events = events,
            NextCursor = hasMore ? events[^1].Id : null,
        };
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