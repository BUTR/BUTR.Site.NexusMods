using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Domain.Dispatch;

/// <summary>
/// Dispatches domain events in two phases. Before-commit handlers run inside the writer's open transaction and
/// write through its unit of write, so derived data and outbox rows commit with their source. After-commit handlers
/// run once the writer has committed, outside any transaction, for effects that must follow the commit.
/// </summary>
public interface IEventPublisher
{
    ValueTask PublishBeforeCommitAsync(IReadOnlyCollection<IAppEvent> events, IUnitOfWrite unitOfWrite, CancellationToken ct = default);

    /// <summary>Handler failures are logged, not thrown: the write they follow is already committed.</summary>
    ValueTask PublishAfterCommitAsync(IReadOnlyCollection<IAppEvent> events, CancellationToken ct = default);
}
