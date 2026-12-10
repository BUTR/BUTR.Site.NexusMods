using BUTR.Site.NexusMods.Domain.Primitives;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record EventsPageModel
{
    public required IReadOnlyList<EventModel> Events { get; init; }
    public EventId? NextCursor { get; init; }
}