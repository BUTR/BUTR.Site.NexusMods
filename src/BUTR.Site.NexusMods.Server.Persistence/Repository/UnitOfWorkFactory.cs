using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.Extensions.DependencyInjection;

using System;

namespace BUTR.Site.NexusMods.Server.Persistence.Repository;

/// <remarks>
/// An explicit tenant applies to the created unit only; the ambient tenant is left untouched, so code that
/// continues after a <c>CreateUnitOf*(TenantId.None)</c> keeps its own tenant filters.
/// </remarks>
[ScopedService<IUnitOfWorkFactory>]
internal class UnitOfWorkFactory : IUnitOfWorkFactory
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ITenantContextAccessor _tenantContextAccessor;

    public UnitOfWorkFactory(IServiceProvider serviceProvider, ITenantContextAccessor tenantContextAccessor)
    {
        _serviceProvider = serviceProvider;
        _tenantContextAccessor = tenantContextAccessor;
    }

    public IUnitOfRead CreateUnitOfRead() => CreateUnitOfRead(AmbientTenant());

    public IUnitOfRead CreateUnitOfRead(TenantId tenant) => ActivatorUtilities.CreateInstance<UnitOfRead>(_serviceProvider, tenant);

    public IUnitOfWrite CreateUnitOfWrite() => CreateUnitOfWrite(AmbientTenant());

    public IUnitOfWrite CreateUnitOfWrite(TenantId tenant) => ActivatorUtilities.CreateInstance<UnitOfWrite>(_serviceProvider, tenant);

    private TenantId AmbientTenant()
    {
        var tenant = _tenantContextAccessor.Current;
        if (tenant == TenantId.Error)
            throw new InvalidOperationException("Tenant context is not set.");
        return tenant;
    }
}
