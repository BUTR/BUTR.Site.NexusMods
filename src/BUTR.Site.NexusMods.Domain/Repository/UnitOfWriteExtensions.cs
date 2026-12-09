using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Domain.Repository;

public static class UnitOfWriteExtensions
{
    /// <summary>
    /// Replaces every row matching <paramref name="removePredicate"/> with <paramref name="entities"/>
    /// in a single transaction and returns the number of entities written.
    /// </summary>
    public static async Task<int> ReplaceAllAsync<TEntity>(
        this IUnitOfWrite unitOfWrite,
        Expression<Func<TEntity, bool>> removePredicate,
        IReadOnlyCollection<TEntity> entities,
        CancellationToken ct = default)
        where TEntity : class, IEntity
    {
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await unitOfWrite.RemoveWhereAsync(removePredicate, ct2);
            unitOfWrite.AddRange(entities);
            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return entities.Count;
    }
}