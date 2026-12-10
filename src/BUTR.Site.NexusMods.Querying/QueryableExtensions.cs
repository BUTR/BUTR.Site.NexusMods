using BUTR.Site.NexusMods.Domain.Utils;
using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.Internal;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

using FilterOperator = BUTR.Site.NexusMods.Querying.DynamicExpressions.FilterOperator;

namespace BUTR.Site.NexusMods.Querying;

internal static class QueryableExtensions
{
    extension<TEntity>(IQueryable<TEntity> queryable)
    {
        /// <summary>
        /// Orders by the requested sorts, then by <paramref name="fallbackSorts"/> (ascending) for any of them
        /// not already used. The fallback replaces the request when no requested name resolves, and it must
        /// end in a unique key so that pages do not overlap or skip rows.
        /// </summary>
        public IQueryable<TEntity> WithSort(PagingQuery query, IReadOnlyList<string> fallbackSorts)
        {
            var ctx = GetDbContext(queryable);
            var entityPropertyNames = ctx?.Model.FindEntityType(typeof(TEntity))?.GetProperties()
                .Where(x => IsSortableType(x.ClrType) && x.PropertyInfo?.IsDefined(typeof(NotQueryableAttribute)) != true)
                .Select(x => x.Name).ToHashSet();
            var propertyNames = typeof(TEntity).GetProperties()
                .Where(x => IsSortableType(x.PropertyType) && !x.IsDefined(typeof(NotQueryableAttribute)))
                .Select(x => x.Name).ToHashSet();

            bool Resolves(string name) => entityPropertyNames?.Contains(name) == true || propertyNames.Contains(name);

            var sortings = query.GetSortsParsed().Where(x => Resolves(x.Name)).ToList();
            foreach (var name in fallbackSorts)
            {
                if (Resolves(name) && sortings.TrueForAll(x => x.Name != name))
                    sortings.Add(new SortTerm(name));
            }

            IOrderedQueryable<TEntity>? ordered = null;
            foreach (var sorting in sortings)
            {
                if (entityPropertyNames is not null && entityPropertyNames.Contains(sorting.Name))
                {
                    if (ordered is null)
                        ordered = sorting.Descending ? queryable.OrderByDescending(x => EF.Property<object>(x!, sorting.Name)) : queryable.OrderBy(x => EF.Property<object>(x!, sorting.Name));
                    else
                        ordered = sorting.Descending ? ordered.ThenByDescending(x => EF.Property<object>(x!, sorting.Name)) : ordered.ThenBy(x => EF.Property<object>(x!, sorting.Name));
                }
                else
                {
                    var predicate = DynamicExpressions.DynamicExpressions.GetPropertyGetter<TEntity>(sorting.Name);
                    if (ordered is null)
                        ordered = sorting.Descending ? queryable.OrderByDescending(predicate) : queryable.OrderBy(predicate);
                    else
                        ordered = sorting.Descending ? ordered.ThenByDescending(predicate) : ordered.ThenBy(predicate);
                }
            }

            return ordered ?? queryable;
        }

        public IQueryable<TEntity> WithFilter(PagingQuery query)
        {
            var filters = query.GetFiltersParsed();

            foreach (var filter in filters.Select(GetFilteringPredicate<TEntity>).OfType<Expression<Func<TEntity, bool>>>())
                queryable = queryable.Where(filter);

            return queryable;
        }
    }


    /// <summary>
    /// Only scalar members order meaningfully and translate; collections and nested objects count as unknown names.
    /// </summary>
    internal static bool IsSortableType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        type = VogenUtils.ConvertValueObject(type);
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) || (type.IsValueType && !typeof(System.Collections.IEnumerable).IsAssignableFrom(type));
    }

    private static DbContext? GetDbContext(IQueryable query)
    {
        const BindingFlags bindingFlags = BindingFlags.NonPublic | BindingFlags.Instance;

        if (query.Provider is not EntityQueryProvider) return null;
        if (typeof(EntityQueryProvider).GetField("_queryCompiler", bindingFlags) is not { } queryCompilerField) return null;
        if (queryCompilerField.GetValue(query.Provider) is not QueryCompiler queryCompiler) return null;
        if (queryCompiler.GetType().GetField("_queryContextFactory", bindingFlags) is not { } queryContextFactoryField) return null;
        if (queryContextFactoryField.GetValue(queryCompiler) is not RelationalQueryContextFactory queryContextFactory) return null;
        if (typeof(RelationalQueryContextFactory).GetProperty("Dependencies", bindingFlags) is not { } dependenciesProperty) return null;
        if (dependenciesProperty.GetValue(queryContextFactory) is not QueryContextDependencies dependencies) return null;

        return dependencies.StateManager.Context;
    }

    /// <summary>
    /// A term matches when any of its names matches any of its values; a negated operator matches when none
    /// does. Names, values or operator/type pairs that cannot be built are skipped; a term with nothing left
    /// is dropped, since the filter DSL is public input and must not fail the request.
    /// </summary>
    private static Expression<Func<TEntity, bool>>? GetFilteringPredicate<TEntity>(FilterTerm filter)
    {
        var op = Convert(filter.OperatorParsed);
        var param = Expression.Parameter(typeof(TEntity));

        Expression? anyMatch = null;
        foreach (var name in filter.Names)
        {
            if (string.IsNullOrEmpty(name) || typeof(TEntity).GetProperty(name) is not { } propertyInfo || propertyInfo.IsDefined(typeof(NotQueryableAttribute)))
                continue;

            foreach (var value in filter.Values)
            {
                if (!TryConvertValue(propertyInfo.PropertyType, value, out var converted))
                    continue;

                Expression match;
                try
                {
                    match = DynamicExpressions.DynamicExpressions.GetFilter(param, name, op, converted, filter.OperatorIsCaseInsensitive);
                }
                catch (Exception)
                {
                    continue;
                }

                anyMatch = anyMatch is null ? match : Expression.OrElse(anyMatch, match);
            }
        }

        if (anyMatch is null)
            return null;

        if (filter.OperatorIsNegated || filter.OperatorParsed == Paging.FilterOperator.NotEquals)
            anyMatch = Expression.Not(anyMatch);

        return Expression.Lambda<Func<TEntity, bool>>(anyMatch, param);
    }

    // Negation is applied over the whole term, so every operator maps to its positive form.
    private static FilterOperator Convert(Paging.FilterOperator op) => op switch
    {
        Paging.FilterOperator.Equals => FilterOperator.Equals,
        Paging.FilterOperator.NotEquals => FilterOperator.Equals,
        Paging.FilterOperator.GreaterThan => FilterOperator.GreaterThan,
        Paging.FilterOperator.GreaterThanOrEqualTo => FilterOperator.GreaterThanOrEqual,
        Paging.FilterOperator.LessThan => FilterOperator.LessThan,
        Paging.FilterOperator.LessThanOrEqualTo => FilterOperator.LessThanOrEqual,
        Paging.FilterOperator.Contains => FilterOperator.Contains,
        Paging.FilterOperator.StartsWith => FilterOperator.StartsWith,
        Paging.FilterOperator.EndsWith => FilterOperator.EndsWith,
        _ => throw new ArgumentOutOfRangeException(nameof(op), op, null),
    };

    private static bool TryConvertValue(Type type, string rawValue, [NotNullWhen((true))] out object? value)
    {
        type = VogenUtils.ConvertValueObject(type);

        if (type.IsEnum)
            return Enum.TryParse(type, rawValue, out value);

        if (type.IsArray)
            type = type.GetElementType()!;

        if (type is { IsGenericType: true, GenericTypeArguments.Length: 1 })
            type = type.GenericTypeArguments[0];

        switch (Type.GetTypeCode(type))
        {
            case TypeCode.String:
            {
                value = rawValue;
                return true;
            }
            case TypeCode.Byte:
            {
                var result = byte.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.SByte:
            {
                var result = sbyte.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.UInt16:
            {
                var result = ushort.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.UInt32:
            {
                var result = uint.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.UInt64:
            {
                var result = ulong.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Int16:
            {
                var result = short.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Int32:
            {
                var result = int.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Int64:
            {
                var result = long.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Decimal:
            {
                var result = decimal.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Double:
            {
                var result = double.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Single:
            {
                var result = float.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Boolean:
            {
                var result = bool.TryParse(rawValue, out var val);
                value = val;
                return result;
            }
            case TypeCode.Char:
            {
                if (rawValue.Length == 0)
                {
                    value = null;
                    return false;
                }
                value = rawValue[0];
                return true;
            }
            case TypeCode.DateTime:
            {
                var result = DateTime.TryParse(rawValue, null, DateTimeStyles.RoundtripKind, out var val);
                value = DateTime.SpecifyKind(val, DateTimeKind.Utc);
                return result;
            }
        }

        var typeConverter = TypeDescriptor.GetConverter(type);
        if (typeConverter.CanConvertFrom(typeof(string)))
        {
            try
            {
                value = typeConverter.ConvertFrom(rawValue)!;
                return true;
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }

        try
        {
            value = System.Convert.ChangeType(rawValue, type);
            return true;
        }
        catch (Exception)
        {
            value = null;
            return false;
        }
    }
}