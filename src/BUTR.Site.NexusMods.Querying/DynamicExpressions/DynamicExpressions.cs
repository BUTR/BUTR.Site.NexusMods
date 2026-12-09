using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace BUTR.Site.NexusMods.Querying.DynamicExpressions;

/// <summary>
/// Static class for creating dynamic expressions.
/// </summary>
internal static class DynamicExpressions
{
    private static readonly MethodInfo _toStringMethod = typeof(object).GetMethod("ToString")!;

    private static readonly MethodInfo _stringContainsMethod = typeof(string).GetMethod("Contains", [typeof(string)])!;
    private static readonly MethodInfo _stringContainsMethodIgnoreCase = typeof(string).GetMethod("Contains", [typeof(string), typeof(StringComparison)])!;
    private static readonly MethodInfo _enumerableContainsMethod = typeof(Enumerable).GetMethods().Where(x => string.Equals(x.Name, "Contains", StringComparison.OrdinalIgnoreCase)).Single(x => x.GetParameters().Length == 2).MakeGenericMethod(typeof(string));
    private static readonly MethodInfo _dictionaryContainsKeyMethod = typeof(Dictionary<string, string>).GetMethods().Single(x => string.Equals(x.Name, "ContainsKey", StringComparison.OrdinalIgnoreCase));
    private static readonly MethodInfo _dictionaryContainsValueMethod = typeof(Dictionary<string, string>).GetMethods().Single(x => string.Equals(x.Name, "ContainsValue", StringComparison.OrdinalIgnoreCase));

    private static readonly MethodInfo _endsWithMethod = typeof(string).GetMethod("EndsWith", [typeof(string)])!;
    private static readonly MethodInfo _isNullOrEmptyMethod = typeof(string).GetMethod("IsNullOrEmpty", [typeof(string)])!;
    private static readonly MethodInfo _startsWithMethod = typeof(string).GetMethod("StartsWith", [typeof(string)])!;
    private static readonly MethodInfo _toLowerMethod = typeof(string).GetMethod("ToLower", Type.EmptyTypes)!;

    /// <summary>
    /// Creates a property getter expression for a given property.
    /// </summary>
    public static Expression<Func<TEntity, object>> GetPropertyGetter<TEntity>(string property)
    {
        ArgumentNullException.ThrowIfNull(property);

        var param = Expression.Parameter(typeof(TEntity));
        var prop = param.GetNestedProperty(property);
        var convertedProp = Expression.Convert(prop, typeof(object));
        return Expression.Lambda<Func<TEntity, object>>(convertedProp, param);
    }

    /// <summary>
    /// Builds the filter body for one property and value. <paramref name="ignoreCase"/> applies to string and
    /// string-backed value-object properties: both sides are lower-cased, which EF translates to <c>lower()</c>.
    /// </summary>
    public static Expression GetFilter(ParameterExpression param, string property, FilterOperator op, object value, bool ignoreCase)
    {
        Expression valueExpr = Parameterize(value);
        Expression prop = param.GetNestedProperty(property);
        if (ignoreCase && HasStringConversion(prop.Type))
        {
            if (valueExpr.Type == prop.Type)
                valueExpr = Expression.Convert(valueExpr, typeof(string));
            prop = Expression.Convert(prop, typeof(string));
        }
        if (ignoreCase && prop.Type == typeof(string) && valueExpr.Type == typeof(string))
        {
            prop = Expression.Call(prop, _toLowerMethod);
            valueExpr = Expression.Call(valueExpr, _toLowerMethod);
        }
        return CreateFilter(prop, op, value, valueExpr);
    }

    // String-backed value objects (Vogen) expose an explicit conversion to string, which EF translates to the column.
    private static bool HasStringConversion(Type type) => type != typeof(string) && type.IsValueType &&
        Array.Exists(type.GetMethods(BindingFlags.Public | BindingFlags.Static), m =>
            m.Name == "op_Explicit" && m.ReturnType == typeof(string) && m.GetParameters() is [{ } p] && p.ParameterType == type);

    // Wraps the value in a captured holder so EF renders it as a SQL parameter (`@__value`) instead of an inlined
    // literal; a raw Expression.Constant lands in the SQL text and the compiled-query cache key, defeating plan reuse.
    private static Expression Parameterize(object value)
    {
        var holder = Activator.CreateInstance(typeof(ValueHolder<>).MakeGenericType(value.GetType()), value)!;
        return Expression.Property(Expression.Constant(holder), nameof(ValueHolder<object>.Value));
    }

    private sealed class ValueHolder<T>(T value)
    {
        public T Value { get; } = value;
    }

    private static Expression CreateFilter(Expression prop, FilterOperator op, object rawValue, Expression value) => op switch
    {
        FilterOperator.Equals => RobustEquals(prop, rawValue, value),
        FilterOperator.GreaterThan => Expression.GreaterThan(prop, value),
        FilterOperator.LessThan => Expression.LessThan(prop, value),
        FilterOperator.ContainsIgnoreCase => Expression.Call(AsString(prop), _stringContainsMethodIgnoreCase, AsString(value), Expression.Constant(StringComparison.OrdinalIgnoreCase)),
        FilterOperator.Contains => GetContainsMethodCallExpression(prop, value),
        FilterOperator.NotContains => Expression.Not(GetContainsMethodCallExpression(prop, value)),
        FilterOperator.ContainsKey => Expression.Call(prop, _dictionaryContainsKeyMethod, AsString(value)),
        FilterOperator.NotContainsKey => Expression.Not(Expression.Call(prop, _dictionaryContainsKeyMethod, AsString(value))),
        FilterOperator.ContainsValue => Expression.Call(prop, _dictionaryContainsValueMethod, AsString(value)),
        FilterOperator.NotContainsValue => Expression.Not(Expression.Call(prop, _dictionaryContainsValueMethod, AsString(value))),
        FilterOperator.StartsWith => Expression.Call(AsString(prop), _startsWithMethod, AsString(value)),
        FilterOperator.EndsWith => Expression.Call(AsString(prop), _endsWithMethod, AsString(value)),
        FilterOperator.DoesntEqual => Expression.Not(RobustEquals(prop, rawValue, value)),
        FilterOperator.GreaterThanOrEqual => Expression.GreaterThanOrEqual(prop, value),
        FilterOperator.LessThanOrEqual => Expression.LessThanOrEqual(prop, value),
        FilterOperator.IsEmpty => Expression.Call(_isNullOrEmptyMethod, AsString(prop)),
        FilterOperator.IsNotEmpty => Expression.Not(Expression.Call(_isNullOrEmptyMethod, AsString(prop))),
        _ => throw new NotImplementedException(),
    };

    private static Expression RobustEquals(Expression prop, object rawValue, Expression value)
    {
        if (prop.Type == typeof(bool) && bool.TryParse(rawValue.ToString(), out var val))
        {
            return Expression.Equal(prop, Expression.Constant(val));
        }

        if (TypeDescriptor.GetConverter(prop.Type) is { } typeConverter && typeConverter.CanConvertFrom(rawValue.GetType()))
        {
            return Expression.Equal(prop, Expression.Convert(value, prop.Type));
        }

        return Expression.Equal(prop, value);
    }

    private static Expression GetContainsMethodCallExpression(Expression prop, Expression value)
    {
        var type = Nullable.GetUnderlyingType(value.Type) ?? value.Type;

        if (type == typeof(string))
            return Expression.Call(prop, _stringContainsMethod, AsString(value));
        if (TypeDescriptor.GetConverter(type) is { } typeConverter && typeConverter.CanConvertTo(typeof(string)))
            return Expression.Call(AsString(prop), _stringContainsMethod, AsString(value));
        if (type.GetInterfaces().Contains(typeof(IDictionary)))
            return Expression.Or(Expression.Call(prop, _dictionaryContainsKeyMethod, AsString(value)), Expression.Call(prop, _dictionaryContainsValueMethod, AsString(value)));
        if (type.GetInterfaces().Contains(typeof(IEnumerable)))
            return Expression.Call(_enumerableContainsMethod, prop, AsString(value));

        throw new NotImplementedException($"{type} contains is not implemented.");
    }

    private static Expression AsString(Expression constant)
    {
        var type = Nullable.GetUnderlyingType(constant.Type) ?? constant.Type;

        if (type == typeof(string))
            return constant;

        if (TypeDescriptor.GetConverter(type) is { } typeConverter && typeConverter.CanConvertTo(typeof(string)))
            return Expression.Convert(constant, typeof(string));

        var convertedExpr = Expression.Convert(constant, typeof(object));
        return Expression.Call(convertedExpr, _toStringMethod);
    }
}