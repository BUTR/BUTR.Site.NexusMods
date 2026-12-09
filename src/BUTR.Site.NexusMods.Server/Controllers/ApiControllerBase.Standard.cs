using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Server.ApiResults;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using System;

namespace BUTR.Site.NexusMods.Server.Controllers;

partial class ApiControllerBase
{
    [NonAction]
    protected ApiResult<T?> ApiOk<T>(T? value) => ApiResult(value);

    [NonAction]
    protected ApiResultNoContent ApiNoContent() => ApiNoContent(Result.Success());

    [NonAction]
    protected ApiResultCreated ApiCreated<T>(Uri locationUri) => ApiResultCreated(locationUri);

    [NonAction]
    protected ApiResultCreated ApiCreated<T>(string? actionName) => ApiResultCreated(actionName, null, null);

    [NonAction]
    protected ApiResultCreated ApiCreated<T>(string? actionName, object? routeValues) => ApiResultCreated(actionName, null, routeValues);

    [NonAction]
    protected ApiResultCreated ApiCreated(string? actionName, string? controllerName, object? routeValues) =>
        ApiResultCreated(actionName, controllerName, routeValues);

    [NonAction]
    protected ApiResultAccepted<T?> ApiAccepted<T>(Uri locationUri, T? value) => ApiResultAccepted(locationUri, value);

    [NonAction]
    protected ApiResultAccepted<T?> ApiAccepted<T>(string? actionName, T? value) => ApiResultAccepted(actionName, null, null, value);

    [NonAction]
    protected ApiResultAccepted<T?> ApiAccepted<T>(string? actionName, object? routeValues, T? value) => ApiResultAccepted(actionName, null, routeValues, value);

    [NonAction]
    protected ApiResultAccepted<T?> ApiAccepted<T>(string? actionName, string? controllerName, object? routeValues, T? value) =>
        ApiResultAccepted(actionName, controllerName, routeValues, value);

    [NonAction]
    protected ApiResult ApiBadRequest(string error) => ApiResultError(error, StatusCodes.Status400BadRequest);
}