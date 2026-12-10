using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetEventsSince;

public sealed record GetEventsSinceQuery(EventId? Since = null, int Limit = GetEventsSinceQuery.DefaultLimit, string? ModuleId = null) : IAppQuery<EventsPageModel>
{
    public const int DefaultLimit = 100;
    public const int MaxLimit = 200;
}