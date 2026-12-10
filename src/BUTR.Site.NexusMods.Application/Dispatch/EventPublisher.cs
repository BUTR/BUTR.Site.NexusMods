using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Dispatch;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using System.Collections.Concurrent;
using System.Reflection;

namespace BUTR.Site.NexusMods.Application.Dispatch;

[ScopedService<IEventPublisher>]
internal sealed class EventPublisher(IServiceProvider serviceProvider, ILogger<EventPublisher> logger) : IEventPublisher
{
    private delegate ValueTask Dispatch(EventPublisher publisher, IAppEvent appEvent, CancellationToken ct);

    private static readonly ConcurrentDictionary<Type, Dispatch> BeforeCommitByEventType = new();
    private static readonly ConcurrentDictionary<Type, Dispatch> AfterCommitByEventType = new();

    private static readonly MethodInfo DispatchBeforeCommitMethod =
        typeof(EventPublisher).GetMethod(nameof(DispatchBeforeCommitAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo DispatchAfterCommitMethod =
        typeof(EventPublisher).GetMethod(nameof(DispatchAfterCommitAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static Dispatch GetDispatch(ConcurrentDictionary<Type, Dispatch> cache, MethodInfo method, Type eventType) =>
        cache.GetOrAdd(eventType, static (type, m) => m.MakeGenericMethod(type).CreateDelegate<Dispatch>(), method);

    private async ValueTask DispatchBeforeCommitAsync<TEvent>(IAppEvent appEvent, CancellationToken ct) where TEvent : IAppEvent
    {
        foreach (var handler in serviceProvider.GetServices<IBeforeCommitAppEventHandler<TEvent>>())
            await handler.Handle((TEvent) appEvent, ct);
    }

    private async ValueTask DispatchAfterCommitAsync<TEvent>(IAppEvent appEvent, CancellationToken ct) where TEvent : IAppEvent
    {
        foreach (var handler in serviceProvider.GetServices<IAfterCommitAppEventHandler<TEvent>>())
        {
            try
            {
                await handler.Handle((TEvent) appEvent, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "After-commit handler {Handler} failed for {Event}", handler.GetType().Name, typeof(TEvent).Name);
            }
        }
    }

    public async ValueTask PublishBeforeCommitAsync(IReadOnlyCollection<IAppEvent> events, IUnitOfWrite unitOfWrite, CancellationToken ct = default)
    {
        foreach (var domainEvent in events)
        {
            var dispatch = GetDispatch(BeforeCommitByEventType, DispatchBeforeCommitMethod, domainEvent.GetType());

            domainEvent.UnitOfWrite = unitOfWrite;
            try
            {
                await dispatch(this, domainEvent, ct);
            }
            finally
            {
                domainEvent.UnitOfWrite = null;
            }
        }
    }

    public async ValueTask PublishAfterCommitAsync(IReadOnlyCollection<IAppEvent> events, CancellationToken ct = default)
    {
        foreach (var domainEvent in events)
            await GetDispatch(AfterCommitByEventType, DispatchAfterCommitMethod, domainEvent.GetType())(this, domainEvent, ct);
    }
}
