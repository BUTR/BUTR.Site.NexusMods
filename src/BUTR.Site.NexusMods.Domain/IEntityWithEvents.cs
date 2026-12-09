using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Domain;

public interface IEntityWithEvents
{
    IReadOnlyCollection<IAppEvent> DomainEvents { get; }

    void ClearDomainEvents();

    /// <summary>
    /// Puts back events harvested by a write that was rolled back, so retrying the write raises them again.
    /// </summary>
    void RestoreDomainEvents(IEnumerable<IAppEvent> events);
}