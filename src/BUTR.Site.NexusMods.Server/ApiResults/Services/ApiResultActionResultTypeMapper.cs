using BUTR.Site.NexusMods.Server.ApiResults.Utils;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

using System;

namespace BUTR.Site.NexusMods.Server.ApiResults.Services;

internal sealed class ApiResultActionResultTypeMapper : IActionResultTypeMapper
{
    private readonly IActionResultTypeMapper _implementation;

    public ApiResultActionResultTypeMapper(IActionResultTypeMapper implementation)
    {
        _implementation = implementation;
    }

    public Type GetResultDataType(Type returnType)
    {
        if (ApiResultUtils.MapApiResultReturnType(returnType) is { } mappedReturnType)
            return mappedReturnType;

        return _implementation.GetResultDataType(returnType);
    }

    public IActionResult Convert(object? value, Type returnType) => _implementation.Convert(value, returnType);
}