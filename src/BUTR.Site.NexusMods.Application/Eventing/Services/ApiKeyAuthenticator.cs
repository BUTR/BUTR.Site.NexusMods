using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

using NodaTime;
using NodaTime.Extensions;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Application.Eventing.Services;

[ScopedService<IApiKeyAuthenticator>]
internal sealed class ApiKeyAuthenticator(
    IUnitOfWorkFactory unitOfWorkFactory,
    IMemoryCache cache,
    TimeProvider timeProvider) : IApiKeyAuthenticator
{
    private static readonly TimeSpan LookupCacheTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan TouchThrottle = TimeSpan.FromMinutes(5);

    private sealed record CachedKey(ApiKeyId Id, string KeyHash, AppUserId UserId, Instant? RevokedAt);

    private sealed record Lookup(CachedKey? Key);

    public async Task<AppUserId?> AuthenticateAsync(string rawKey, CancellationToken ct)
    {
        if (!ApiKeyToken.TryParse(rawKey, out var prefix))
            return null;

        var cached = await GetByPrefixAsync(prefix, ct);
        if (cached is null || cached.RevokedAt is not null)
            return null;

        if (!ApiKeyToken.HashEquals(rawKey, cached.KeyHash))
            return null;

        await TouchAsync(cached.Id, ct);
        return cached.UserId;
    }

    public void Invalidate(string keyPrefix) => cache.Remove(CacheKey(keyPrefix));

    private async Task<CachedKey?> GetByPrefixAsync(string prefix, CancellationToken ct)
    {
        var cacheKey = CacheKey(prefix);
        if (cache.TryGetValue<Lookup>(cacheKey, out var hit) && hit is not null)
            return hit.Key;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);
        var row = await unitOfRead.Query<ApiKeyEntity>()
            .Where(x => x.KeyPrefix == prefix)
            .Select(x => new CachedKey(x.Id, x.KeyHash, x.UserId, x.RevokedAt))
            .FirstOrDefaultAsync(ct);

        cache.Set(cacheKey, new Lookup(row), LookupCacheTtl);
        return row;
    }

    private async Task TouchAsync(ApiKeyId id, CancellationToken ct)
    {
        var touchKey = $"apikey-touch:{id.Value}";
        if (cache.TryGetValue(touchKey, out _))
            return;
        cache.Set(touchKey, true, TouchThrottle);

        var now = timeProvider.GetCurrentInstant();
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);
        await unitOfWrite.Query<ApiKeyEntity>()
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LastUsedAt, now), ct);
    }

    private static string CacheKey(string prefix) => $"apikey:{prefix}";
}