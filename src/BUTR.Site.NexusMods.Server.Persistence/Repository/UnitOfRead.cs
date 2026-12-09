using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using System;
using System.Linq;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Persistence.Repository;

internal class UnitOfRead : IUnitOfRead
{
    private readonly IServiceScope _serviceScope;
    private readonly AppDbContextRead _dbContext;

    public UnitOfRead(IServiceScopeFactory serviceScopeFactory, TenantId tenant)
    {
        _serviceScope = serviceScopeFactory.CreateScope();
        var dbContextFactory = _serviceScope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContextRead>>();
        _dbContext = dbContextFactory.CreateDbContext();
        _dbContext.CurrentTenant = tenant;
    }

    public IQueryable<TEntity> Query<TEntity>() where TEntity : class, IEntity
    {
        return _dbContext.Set<TEntity>();
    }

    public void Dispose()
    {
        _dbContext.Dispose();

        _serviceScope.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await _dbContext.DisposeAsync();

        if (_serviceScope is IAsyncDisposable serviceScopeAsyncDisposable)
            await serviceScopeAsyncDisposable.DisposeAsync();
        else
            _serviceScope.Dispose();
    }
}