using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Domain;

public static class QueryableExtensions
{
    public static IQueryable<TSource> WhereIf<TSource>(this IQueryable<TSource> source, bool condition, Expression<Func<TSource, bool>> predicate) =>
        condition ? source.Where(predicate) : source;

    public static IQueryable<TSource> OrderByIf<TSource>(this IQueryable<TSource> source, bool condition, Func<IQueryable<TSource>, IOrderedQueryable<TSource>> orderBy) =>
        condition ? orderBy(source) : source;
}