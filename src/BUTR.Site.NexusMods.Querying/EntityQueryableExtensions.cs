using BUTR.Site.NexusMods.Domain.Exceptions;

using Microsoft.EntityFrameworkCore;

using System;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Querying;

public static class EntityQueryableExtensions
{
    extension<TEntity>(IQueryable<TEntity> source) where TEntity : class
    {
        /// <summary>
        /// Returns the first matching entity, or throws <see cref="NotFoundException"/> named after
        /// <typeparamref name="TEntity"/> when none matches.
        /// </summary>
        public async Task<TEntity> FirstOrThrowAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default) =>
            await source.FirstOrDefaultAsync(predicate, ct) ?? throw NotFound<TEntity>();

        /// <inheritdoc cref="EntityQueryableExtensions.FirstOrThrowAsync{TEntity}(System.Linq.IQueryable{TEntity},System.Linq.Expressions.Expression{System.Func{TEntity,bool}},System.Threading.CancellationToken)"/>
        public async Task<TEntity> FirstOrThrowAsync(CancellationToken ct = default) =>
            await source.FirstOrDefaultAsync(ct) ?? throw NotFound<TEntity>();

        public async Task<TEntity> FirstOrThrowAsync(Expression<Func<TEntity, bool>> predicate, string message, CancellationToken ct = default) =>
            await source.FirstOrDefaultAsync(predicate, ct) ?? throw new NotFoundException(message);

        /// <inheritdoc cref="EntityQueryableExtensions.FirstOrThrowAsync{TEntity}(System.Linq.IQueryable{TEntity},System.Linq.Expressions.Expression{System.Func{TEntity,bool}},string,System.Threading.CancellationToken)"/>
        public async Task<TEntity> FirstOrThrowAsync(string message, CancellationToken ct = default) =>
            await source.FirstOrDefaultAsync(ct) ?? throw new NotFoundException(message);
    }

    // Overloads that throw NotFoundException with a caller-supplied message instead of the generated one.

    // Uses the entity's name without the "Entity" suffix (AppUserEntity -> "AppUser not found!").
    private static NotFoundException NotFound<TEntity>()
    {
        var name = typeof(TEntity).Name;
        if (name.EndsWith("Entity", StringComparison.Ordinal))
            name = name[..^"Entity".Length];
        return new NotFoundException($"{name} not found!");
    }
}