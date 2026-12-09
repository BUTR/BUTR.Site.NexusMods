using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.AspNetCore.Mvc;

using System;
using System.Reflection;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.ApiResults.Utils;

internal static class ApiResultUtils
{
    public static Type? MapApiResultReturnType(Type returnType)
    {
        if (returnType == typeof(ApiResult) || returnType == typeof(ApiResultNoContent))
            return typeof(ApiResultModel);

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ApiResultPagingStream<>))
            return typeof(ApiResultPagingStreamSchema<>).MakeGenericType(returnType.GenericTypeArguments[0]);

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ApiResultPaging<>))
            return typeof(ApiResultModel<>).MakeGenericType(typeof(Paging<>).MakeGenericType(returnType.GenericTypeArguments[0]));

        if (returnType.IsGenericType && IsSubclassOfGeneric(returnType, typeof(ApiResult<>)))
            return typeof(ApiResultModel<>).MakeGenericType(returnType.GenericTypeArguments[0]);

        return null;
    }

    private static bool IsSubclassOfGeneric(Type current, Type genericBase)
    {
        do
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == genericBase)
                return true;
        }
        while ((current = current.BaseType!) != null);
        return false;
    }


    public static bool IsReturnTypeApiResult(MethodInfo? methodInfo)
    {
        if (methodInfo is null) return false;

        var returnType = GetReturnType(methodInfo);

        return IsApiResult(returnType) ||
               IsApiResultGeneric(returnType, out _);
    }

    public static bool IsApiResult(Type? type)
    {
        if (type is null) return false;

        if (type == typeof(ApiResult) || type == typeof(ApiResultNoContent) || type.IsSubclassOf(typeof(ApiResult)))
            return true;

        // Walk up inheritance chain for generic ApiResult<T>
        while (type != null! && type != typeof(object))
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ApiResult<>))
                return true;

            type = type.BaseType!;
        }

        return false;
    }

    public static bool IsApiResultGeneric(Type? type, out Type? genericArg)
    {
        genericArg = null;
        if (type is null) return false;

        while (type != null! && type != typeof(object))
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ApiResult<>))
            {
                genericArg = type.GetGenericArguments()[0];
                return true;
            }

            type = type.BaseType!;
        }

        return false;
    }

    private static Type GetReturnType(MethodInfo methodInfo)
    {
        var returnType = methodInfo.ReturnType;
        if (IsTaskType(returnType))
            returnType = returnType.GenericTypeArguments[0];

        return returnType;
    }

    public static bool IsTaskType(Type type)
    {
        if (!type.IsGenericType) return false;
        var genericType = type.GetGenericTypeDefinition();
        return genericType == typeof(Task<>) || genericType == typeof(ValueTask<>);
    }
}