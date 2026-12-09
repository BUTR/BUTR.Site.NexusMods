using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Application.Events;

/// <summary>
/// Handles an event once the writer has committed, outside any transaction and with no unit of write attached.
/// For effects that must follow the commit and need no guarantee, such as cache invalidation; anything that must
/// happen belongs in an outbox row written by an <see cref="IBeforeCommitAppEventHandler{TEvent}"/>.
/// A throw is logged and does not reach the writer, whose data is already committed.
/// Register with <c>[ScopedService&lt;IAfterCommitAppEventHandler&lt;TEvent&gt;&gt;]</c>.
/// </summary>
public interface IAfterCommitAppEventHandler<in TEvent> where TEvent : IAppEvent
{
    ValueTask Handle(TEvent evt, CancellationToken ct);
}
