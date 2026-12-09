using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Application.Events;

/// <summary>
/// Handles an event inside the writer's open transaction, before it commits; <c>evt.GetUnitOfWrite()</c> is the
/// writer's unit of write. Database writes only (derived data, outbox rows): a throw rolls back the write that raised
/// the event, and nothing done here may be visible outside the database. Side effects go through an outbox row, or
/// in an <see cref="IAfterCommitAppEventHandler{TEvent}"/> when they must follow the commit.
/// Register with <c>[ScopedService&lt;IBeforeCommitAppEventHandler&lt;TEvent&gt;&gt;]</c>.
/// </summary>
public interface IBeforeCommitAppEventHandler<in TEvent> where TEvent : IAppEvent
{
    ValueTask Handle(TEvent evt, CancellationToken ct);
}
