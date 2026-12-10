using BUTR.Site.NexusMods.Domain.Primitives;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record CrashTriageEventsPageModel
{
    public required IReadOnlyList<EventModel> Events { get; init; }

    /// <summary>The last event's id when another page exists, otherwise null; kept for callers of the original feed.</summary>
    public EventId? NextCursor { get; init; }

    /// <summary>Where the next call resumes: the last event's id, or the cursor passed in when the page is empty.</summary>
    public EventId? Cursor { get; init; }

    public required bool HasMore { get; init; }
}
