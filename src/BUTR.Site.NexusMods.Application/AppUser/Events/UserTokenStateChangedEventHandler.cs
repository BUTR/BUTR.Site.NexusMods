using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Application.AppUser.Events;

/// <summary>
/// After commit: invalidating earlier would let a concurrent request refill the cache from the old, still-committed row.
/// </summary>
[ScopedService<IAfterCommitAppEventHandler<UserTokenStateChangedEvent>>]
internal sealed class UserTokenStateChangedEventHandler(
    IUserTokenStateCache tokenStateCache) : IAfterCommitAppEventHandler<UserTokenStateChangedEvent>
{
    public ValueTask Handle(UserTokenStateChangedEvent evt, CancellationToken ct)
    {
        tokenStateCache.Invalidate(evt.UserId);
        return ValueTask.CompletedTask;
    }
}
