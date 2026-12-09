using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using System;
using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Server.ApiResults;

[ProducesResponseType(StatusCodes.Status202Accepted)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public sealed record ApiResultAccepted<TValue> : ApiResult<TValue>
{
    public static implicit operator ApiResultAccepted<TValue?>(ApiResult apiResult) => new(null, null, null, null, default, apiResult.Error);

    private static AcceptedResult ToAcceptedResult(Uri locationUri, ApiResult<TValue> apiResult) => new(locationUri, apiResult.Value);
    private static AcceptedAtActionResult ToAcceptedAtActionResult(string? actionName, string? controllerName, object? routeValues, ApiResult<TValue> apiResult) => new(actionName, controllerName, routeValues, apiResult.Value);

    public static ApiResultAccepted<TValue?> FromResultAction(string? actionName, string? controllerName, object? routeValues, TValue? data)
    {
        return new ApiResultAccepted<TValue?>(null, controllerName, actionName, routeValues, data, null);
    }
    public static ApiResultAccepted<TValue?> FromResultLocationUri(Uri locationUri, TValue? data = default)
    {
        return new ApiResultAccepted<TValue?>(locationUri, null, null, null, data, null);
    }

    public Uri? LocationUri { get; }
    public string? ControllerName { get; }
    public string? ActionName { get; }
    public object? RouteValues { get; }


    [SetsRequiredMembers]
    private ApiResultAccepted(Uri? locationUri, string? controllerName, string? actionName, object? routeValues, TValue? value, ProblemDetails? error) : base(value, error)
    {
        LocationUri = locationUri;
        ControllerName = controllerName;
        ActionName = actionName;
        RouteValues = routeValues;
    }

    public override IActionResult Convert() => Error is not null
        ? ToObjectResult(this)
        : LocationUri is not null
            ? ToAcceptedResult(LocationUri, this)
            : ToAcceptedAtActionResult(ActionName, ControllerName, RouteValues, this);
}