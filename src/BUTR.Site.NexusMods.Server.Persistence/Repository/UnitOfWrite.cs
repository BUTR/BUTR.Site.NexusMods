using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Dispatch;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Persistence.Repository;

internal class UnitOfWrite : IUnitOfWrite
{
    private abstract class PendingUpsertBatch
    {
        public abstract IReadOnlyList<object> UntypedEntities { get; }

        public abstract Task FlushAsync(UnitOfWrite unitOfWrite, CancellationToken ct);
    }

    /// <summary>
    /// Insert-or-ignore of one entity type. With <see cref="HarvestEvents"/> set, the domain events of the entities
    /// are harvested at flush time and only for rows the insert actually wrote (<c>RETURNING</c> of the
    /// <c>ON CONFLICT DO NOTHING</c>); events of rows that already existed are dropped.
    /// </summary>
    private sealed class PendingUpsertBatch<TEntity> : PendingUpsertBatch where TEntity : class, IEntity
    {
        public PendingUpsertBatch(bool harvestEvents) => HarvestEvents = harvestEvents;

        public bool HarvestEvents { get; }

        public List<TEntity> Entities { get; } = [];

        public override IReadOnlyList<object> UntypedEntities => Entities;

        public override async Task FlushAsync(UnitOfWrite unitOfWrite, CancellationToken ct)
        {
            var upsert = unitOfWrite._dbContext.Set<TEntity>().UpsertRange(Entities).NoUpdate();

            if (HarvestEvents && Entities.Any(x => x is IEntityWithEvents { DomainEvents.Count: > 0 }))
            {
                var inserted = await upsert.RunAndReturnAsync(ct);
                foreach (var row in inserted)
                    unitOfWrite._dbContext.Entry(row).State = EntityState.Detached;

                unitOfWrite.HarvestInsertedDomainEvents(Entities, inserted);
            }
            else
            {
                await upsert.RunAsync(ct);
            }

            foreach (var entity in Entities)
                UpsertTracking.DetachIfAdded(unitOfWrite._dbContext, entity);
        }
    }

    private readonly record struct EntityKey(object?[] Values)
    {
        public bool Equals(EntityKey other) => StructuralComparisons.StructuralEqualityComparer.Equals(Values, other.Values);

        public override int GetHashCode() => StructuralComparisons.StructuralEqualityComparer.GetHashCode(Values);
    }

    private sealed class BuildingBlockProvisioner : IBuildingBlockCollector
    {
        private readonly HashSet<IEntity> _provisioned = []; // entities compare by identity
        private readonly List<PendingUpsertBatch> _order = [];
        private readonly Dictionary<Type, PendingUpsertBatch> _byType = [];

        public bool CollectFrom(IEnumerable<object?> sources)
        {
            foreach (var source in sources)
                (source as IRequiresBuildingBlocks)?.CollectRequiredBuildingBlocks(this);
            return _order.Count > 0;
        }

        public void Require<TEntity>(TEntity buildingBlock) where TEntity : class, IEntity
        {
            if (!_provisioned.Add(buildingBlock))
                return;

            (buildingBlock as IRequiresBuildingBlocks)?.CollectRequiredBuildingBlocks(this);

            if (!_byType.TryGetValue(typeof(TEntity), out var batch))
            {
                batch = new PendingUpsertBatch<TEntity>(harvestEvents: false);
                _byType[typeof(TEntity)] = batch;
                _order.Add(batch);
            }
            ((PendingUpsertBatch<TEntity>) batch).Entities.Add(buildingBlock);
        }

        public async Task FlushAsync(UnitOfWrite unitOfWrite, CancellationToken ct)
        {
            foreach (var batch in _order)
                await batch.FlushAsync(unitOfWrite, ct);

            _order.Clear();
            _byType.Clear();
        }

        public void Reset()
        {
            _order.Clear();
            _byType.Clear();
            _provisioned.Clear();
        }
    }

    private readonly AppDbContextWrite _dbContext;
    private readonly IEventPublisher _eventPublisher;
    private readonly BuildingBlockProvisioner _provisioner = new();
    private const int MaxBeforeCommitEventRounds = 16;

    private readonly List<IAppEvent> _pendingEvents = [];
    private readonly List<IAppEvent> _beforeCommitQueue = [];
    private readonly List<(IEntityWithEvents Entity, IAppEvent[] Events)> _harvested = [];
    private readonly List<PendingUpsertBatch> _pendingUpsertOrder = [];
    private readonly Dictionary<Type, PendingUpsertBatch> _pendingUpsertByType = [];
    private bool _inTransaction;

    public UnitOfWrite(
        IDbContextFactory<AppDbContextWrite> dbContextFactory,
        IEventPublisher eventPublisher,
        TenantId tenant)
    {
        _dbContext = dbContextFactory.CreateDbContext();
        _dbContext.CurrentTenant = tenant;

        _eventPublisher = eventPublisher;
    }

    private void HarvestDomainEvents(IEnumerable<IEntity> entities)
    {
        foreach (var entity in entities.OfType<IEntityWithEvents>())
            EnqueueEvents(TakeDomainEvents(entity));
    }

    private void HarvestInsertedDomainEvents<TEntity>(IReadOnlyList<TEntity> attempted, ICollection<TEntity> inserted) where TEntity : class, IEntity
    {
        var keyGetters = _dbContext.Model.FindEntityType(typeof(TEntity))!.FindPrimaryKey()!.Properties
            .Select(x => x.GetGetter())
            .ToArray();
        EntityKey KeyOf(TEntity entity) => new(Array.ConvertAll(keyGetters, x => x.GetClrValue(entity)));

        var insertedKeys = inserted.Select(KeyOf).ToHashSet();
        foreach (var entity in attempted.OfType<IEntityWithEvents>())
        {
            var events = TakeDomainEvents(entity);
            // Removed on first match so a key repeated within the batch raises its events once.
            if (insertedKeys.Remove(KeyOf((TEntity) entity)))
                EnqueueEvents(events);
        }
    }

    /// <summary>
    /// Events stay recorded against their entity until the write commits, so a rollback can hand them back.
    /// </summary>
    private IAppEvent[] TakeDomainEvents(IEntityWithEvents entity)
    {
        if (entity.DomainEvents.Count == 0)
            return [];

        var events = entity.DomainEvents.ToArray();
        entity.ClearDomainEvents();
        _harvested.Add((entity, events));
        return events;
    }

    /// <summary>
    /// Every event goes through both phases: <see cref="_beforeCommitQueue"/> drains before commit,
    /// <see cref="_pendingEvents"/> is published after it.
    /// </summary>
    private void EnqueueEvents(IReadOnlyCollection<IAppEvent> events)
    {
        if (events.Count == 0) return;
        _pendingEvents.AddRange(events);
        _beforeCommitQueue.AddRange(events);
    }

    private void RestoreHarvestedDomainEvents()
    {
        for (var i = _harvested.Count - 1; i >= 0; i--)
            _harvested[i].Entity.RestoreDomainEvents(_harvested[i].Events);
        _harvested.Clear();
        _pendingEvents.Clear();
        _beforeCommitQueue.Clear();
    }

    /// <summary>
    /// Runs before-commit handlers until they raise no further events, writing what each round added.
    /// </summary>
    private async Task RunBeforeCommitHandlersAsync(CancellationToken ct)
    {
        for (var round = 0; _beforeCommitQueue.Count > 0; round++)
        {
            if (round == MaxBeforeCommitEventRounds)
                throw new InvalidOperationException($"Event handlers were still raising events after {MaxBeforeCommitEventRounds} rounds.");

            var events = _beforeCommitQueue.ToArray();
            _beforeCommitQueue.Clear();

            await _eventPublisher.PublishBeforeCommitAsync(events, this, ct);
            await WriteChangesAsync(ct);
        }
    }

    private async Task WriteChangesAsync(CancellationToken ct)
    {
        await FlushPendingUpsertsAsync(ct);

        await ProvisionBuildingBlocksAsync(_dbContext.ChangeTracker.Entries().Where(x => x.State == EntityState.Added).Select(x => x.Entity), ct);

        HarvestDomainEvents(_dbContext.ChangeTracker.Entries<IEntity>().Select(x => x.Entity));

        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task DispatchPendingEventsAsync(CancellationToken ct)
    {
        if (_inTransaction) return;
        if (_pendingEvents.Count == 0) return;

        var events = _pendingEvents.ToArray();
        _pendingEvents.Clear();

        await _eventPublisher.PublishAfterCommitAsync(events, ct);
    }

    /// <summary>
    /// An upsert makes the stored row equal to <paramref name="entity"/>, so a different tracked instance
    /// with the same key is stale and would block tracking the new one.
    /// </summary>
    private void TrackUpserted<TEntity>(TEntity entity) where TEntity : class, IEntity
    {
        UpsertTracking.DetachSuperseded(_dbContext, _dbContext.Entry(entity));
        UpsertTracking.TrackAsUnchanged(_dbContext, entity);
    }

    private PendingUpsertBatch<TEntity> GetPendingUpsertBatch<TEntity>() where TEntity : class, IEntity
    {
        if (_pendingUpsertByType.TryGetValue(typeof(TEntity), out var existing))
            return (PendingUpsertBatch<TEntity>) existing;

        var batch = new PendingUpsertBatch<TEntity>(harvestEvents: true);
        _pendingUpsertByType[typeof(TEntity)] = batch;
        _pendingUpsertOrder.Add(batch);
        return batch;
    }

    private async Task ProvisionBuildingBlocksAsync(IEnumerable<object?> sources, CancellationToken ct)
    {
        if (_provisioner.CollectFrom(sources))
            await _provisioner.FlushAsync(this, ct);
    }

    private async Task FlushPendingUpsertsAsync(CancellationToken ct)
    {
        if (_pendingUpsertOrder.Count == 0) return;

        await ProvisionBuildingBlocksAsync(_pendingUpsertOrder.SelectMany(x => x.UntypedEntities), ct);

        foreach (var batch in _pendingUpsertOrder)
            await batch.FlushAsync(this, ct);

        _pendingUpsertOrder.Clear();
        _pendingUpsertByType.Clear();
    }

    public IQueryable<TEntity> Query<TEntity>() where TEntity : class, IEntity
    {
        return _dbContext.Set<TEntity>();
    }

    public void Add<TEntity>(TEntity entity) where TEntity : class, IEntity => _dbContext.Set<TEntity>()
        .Add(entity);

    public void AddRange<TEntity>(IEnumerable<TEntity> entities) where TEntity : class, IEntity => _dbContext.Set<TEntity>()
        .AddRange(entities);

    public Task AddOrIgnoreAsync<TEntity>(TEntity entity, CancellationToken ct) where TEntity : class, IEntity
    {
        GetPendingUpsertBatch<TEntity>().Entities.Add(entity);
        return Task.CompletedTask;
    }

    public Task AddOrIgnoreRangeAsync<TEntity>(IReadOnlyCollection<TEntity> entities, CancellationToken ct) where TEntity : class, IEntity
    {
        GetPendingUpsertBatch<TEntity>().Entities.AddRange(entities);
        return Task.CompletedTask;
    }

    public async Task AddOrUpdateAsync<TEntity>(TEntity entity, Expression<Func<TEntity, TEntity, TEntity>> updater, CancellationToken ct) where TEntity : class, IEntity
    {
        await FlushPendingUpsertsAsync(ct);
        await ProvisionBuildingBlocksAsync([entity], ct);

        HarvestDomainEvents([entity]);

        await _dbContext.Set<TEntity>().Upsert(entity)
            .AllowIdentityMatch()
            .WhenMatched(updater)
            .RunAsync(ct);

        TrackUpserted(entity);
    }

    public async Task UpsertAsync<TEntity>(TEntity entity, CancellationToken ct) where TEntity : class, IEntity
    {
        await FlushPendingUpsertsAsync(ct);
        await ProvisionBuildingBlocksAsync([entity], ct);

        HarvestDomainEvents([entity]);

        await _dbContext.Set<TEntity>().Upsert(entity)
            .AllowIdentityMatch()
            .RunAsync(ct);

        TrackUpserted(entity);
    }

    public void Remove<TEntity>(TEntity entity) where TEntity : class, IEntity => _dbContext.Set<TEntity>()
        .Remove(entity);

    public async Task<int> RemoveWhereAsync<TEntity>(Expression<Func<TEntity, bool>> filter, CancellationToken ct) where TEntity : class, IEntity
    {
        await FlushPendingUpsertsAsync(ct);

        if (_dbContext.ChangeTracker.Entries<TEntity>().Any())
            throw new InvalidOperationException("Cannot delete entities while the change tracker has tracked entities.");

        return await _dbContext.Set<TEntity>()
            .Where(filter)
            .ExecuteDeleteAsync(ct);
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken ct)
    {
        await using var tx = await _dbContext.Database.BeginTransactionAsync(ct);
        _inTransaction = true;
        try
        {
            await operation(ct);
            await FlushPendingUpsertsAsync(ct);
            await RunBeforeCommitHandlersAsync(ct);
            await tx.CommitAsync(ct);
            _harvested.Clear();
        }
        catch (Exception)
        {
            RestoreHarvestedDomainEvents();
            _pendingUpsertOrder.Clear();
            _pendingUpsertByType.Clear();
            _provisioner.Reset();
            try
            {
                await tx.RollbackAsync(CancellationToken.None);
            }
            catch (Exception)
            {
                // A broken connection cannot roll back; disposing the transaction discards it, and the original error matters.
            }
            throw;
        }
        finally
        {
            _inTransaction = false;
        }
        await DispatchPendingEventsAsync(ct);
    }

    public async Task LockForTransactionAsync(string key, CancellationToken ct)
    {
        if (!_inTransaction)
            throw new InvalidOperationException("A transaction lock can only be taken inside a transaction.");

        await _dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        if (_inTransaction)
            await WriteChangesAsync(ct);
        else
            await ExecuteInTransactionAsync(WriteChangesAsync, ct);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await _dbContext.DisposeAsync();
    }
}