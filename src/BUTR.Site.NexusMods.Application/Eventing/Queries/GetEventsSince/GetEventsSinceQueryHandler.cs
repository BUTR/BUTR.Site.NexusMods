using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using System;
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
        var role = userService.RoleFor(tenant);
        var limit = Math.Clamp(query.Limit, 1, GetEventsSinceQuery.MaxLimit);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        // An unknown cursor starts from the beginning here; the MCP feed rejects it instead.
        var page = await EventFeedPage.LoadAsync(unitOfRead, userService.UserId, role.IsStaff(), query.Since, null, limit, query.ModuleId, ct);

        var events = page.Events.Select(x => new EventModel
        {
            Id = x.EventId,
            Type = x.Type,
            Tenant = x.TenantId,
            OccurredAt = x.OccurredAt,
            Data = JsonSerializer.Deserialize<JsonElement>(x.Payload),
        }).ToList();

        return new EventsPageModel
        {
            Events = events,
            NextCursor = page.HasMore ? events[^1].Id : null,
        };
    }
}
