namespace BUTR.Site.NexusMods.Domain.Repository;

/// <summary>
/// The queryable surface shared by <see cref="IUnitOfRead"/> and <see cref="IUnitOfWrite"/>.
/// Take this in helpers that only read, so they work from both contexts.
/// </summary>
public interface IQueryContext
{
    IQueryable<TEntity> Query<TEntity>()
        where TEntity : class, IEntity;
}