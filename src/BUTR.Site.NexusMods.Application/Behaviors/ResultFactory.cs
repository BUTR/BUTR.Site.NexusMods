using BUTR.Site.NexusMods.Domain.Exceptions;

using System.Collections.Concurrent;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace BUTR.Site.NexusMods.Application.Behaviors;

internal static class ResultFactory
{
    private static readonly ConcurrentDictionary<Type, Func<DomainException, object>?> Cache = new();

    public static bool TryCreateFailure<TResponse>(DomainException exception, out TResponse response)
    {
        var factory = Cache.GetOrAdd(typeof(TResponse), Build);
        if (factory is null)
        {
            response = default!;
            return false;
        }

        response = (TResponse) factory(exception);
        return true;
    }

    private static Func<DomainException, object>? Build(Type responseType)
    {
        var op = responseType
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "op_Implicit"
                                 && m.ReturnType == responseType
                                 && m.GetParameters() is [{ ParameterType: var p }] && p == typeof(DomainException));
        if (op is null)
            return null;

        var parameter = Expression.Parameter(typeof(DomainException), "exception");
        var body = Expression.Convert(Expression.Call(op, parameter), typeof(object));
        return Expression.Lambda<Func<DomainException, object>>(body, parameter).Compile();
    }
}