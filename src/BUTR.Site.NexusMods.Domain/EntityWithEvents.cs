using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Domain;

public abstract class EntityWithEvents : IEntity, IEntityWithEvents
{
    private readonly List<IAppEvent> _domainEvents = new();
    public IReadOnlyCollection<IAppEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void AddDomainEvent(IAppEvent eventItem) => _domainEvents.Add(eventItem);
    protected void RemoveDomainEvent(IAppEvent eventItem) => _domainEvents.Remove(eventItem);
    public void ClearDomainEvents() => _domainEvents.Clear();
    public void RestoreDomainEvents(IEnumerable<IAppEvent> events) => _domainEvents.InsertRange(0, events);
}