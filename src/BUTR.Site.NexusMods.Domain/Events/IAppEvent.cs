namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Dispatched only through <see cref="Dispatch.IEventPublisher"/>, by the unit of write that harvested it.</summary>
public interface IAppEvent;