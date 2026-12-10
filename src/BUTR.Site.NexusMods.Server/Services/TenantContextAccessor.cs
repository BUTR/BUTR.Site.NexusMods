using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.AspNetCore.Http;

using System.Threading;

namespace BUTR.Site.NexusMods.Server.Services;

/// <summary>
/// Provides an implementation of <see cref="ITenantContextAccessor" /> based on the current execution context.
/// </summary>
[ScopedService<ITenantContextAccessor>]
internal class TenantContextAccessor : ITenantContextAccessor
{
    // The value is stored directly, not behind a shared mutable holder: AsyncLocal's per-context copy-on-write
    // isolates each execution context, so a nested or concurrent set cannot clear the tenant of an outer context.
    // Quartz jobs have no HttpContext fallback, so a cleared tenant there would resolve to Error.
    private static readonly AsyncLocal<TenantId?> _tenantContextCurrent = new();

    public TenantId Current
    {
        get
        {
            if (_tenantContextCurrent.Value is { } localTenant)
                return localTenant;

            if (_httpContextAccessor?.HttpContext?.GetTenant() is { } httpContextTenant)
                return httpContextTenant;

            return TenantId.Error;
        }
        set => _tenantContextCurrent.Value = value;
    }

    private readonly IHttpContextAccessor? _httpContextAccessor;

    public TenantContextAccessor(IHttpContextAccessor? httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }
}