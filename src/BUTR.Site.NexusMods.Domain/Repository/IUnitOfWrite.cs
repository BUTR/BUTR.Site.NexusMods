using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Domain.Repository;

public interface IUnitOfWrite : IQueryContext, IDisposable, IAsyncDisposable
{
    void Add<TEntity>(TEntity entity) where TEntity : class, IEntity;
    void AddRange<TEntity>(IEnumerable<TEntity> entities) where TEntity : class, IEntity;

    /// <summary>Inserts unless the key exists. Domain events are raised only for rows actually inserted.</summary>
    Task AddOrIgnoreAsync<TEntity>(TEntity entity, CancellationToken ct = default) where TEntity : class, IEntity;
    /// <inheritdoc cref="AddOrIgnoreAsync{TEntity}"/>
    Task AddOrIgnoreRangeAsync<TEntity>(IReadOnlyCollection<TEntity> entities, CancellationToken ct = default) where TEntity : class, IEntity;

    Task AddOrUpdateAsync<TEntity>(TEntity entity, Expression<Func<TEntity, TEntity, TEntity>> updater, CancellationToken ct = default) where TEntity : class, IEntity;

    Task UpsertAsync<TEntity>(TEntity entity, CancellationToken ct = default) where TEntity : class, IEntity;

    void Remove<TEntity>(TEntity entity) where TEntity : class, IEntity;

    Task<int> RemoveWhereAsync<TEntity>(Expression<Func<TEntity, bool>> filter, CancellationToken ct = default) where TEntity : class, IEntity;

    /// <summary>
    /// Runs <paramref name="operation"/> in a transaction. Before-commit event handlers run inside it,
    /// so their writes commit or roll back with the operation's; after-commit handlers run once it has committed.
    /// </summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken ct = default);

    /// <summary>
    /// Takes a database lock on <paramref name="key"/> until the current transaction ends, waiting while another
    /// transaction, on any instance, holds it. Only inside <see cref="ExecuteInTransactionAsync"/>.
    /// </summary>
    Task LockForTransactionAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Inside <see cref="ExecuteInTransactionAsync"/> this only writes. Outside one it is a transaction of its own,
    /// with the same event handling.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}