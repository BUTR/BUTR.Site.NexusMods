using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Memory;

using System;
using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

[SingletonService<IUserTokenStateCache>]
internal sealed class UserTokenStateCache(IMemoryCache cache) : IUserTokenStateCache
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private static string Key(AppUserId userId) => $"UserTokenState:{userId.Value}";

    public bool TryGet(AppUserId userId, [NotNullWhen(true)] out UserTokenState? state) => cache.TryGetValue(Key(userId), out state);

    public void Set(AppUserId userId, UserTokenState state) => cache.Set(Key(userId), state, Ttl);

    public void Invalidate(AppUserId userId) => cache.Remove(Key(userId));
}