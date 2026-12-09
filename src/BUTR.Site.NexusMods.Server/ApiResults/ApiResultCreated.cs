using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using System;
using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Server.ApiResults;

[ProducesResponseType(StatusCodes.Status201Created)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public sealed record ApiResultCreated : ApiResult<Uri>
{
    private static CreatedResult ToCreatedResult(Uri locationUri) => new(locationUri, null);
    private static CreatedAtActionResult ToCreatedAtActionResult(string? actionName, string? controllerName, object? routeValues) => new(actionName, controllerName, routeValues, null);

    public static ApiResultCreated FromResultAction(string? actionName, string? controllerName, object? routeValues)
    {
        return new ApiResultCreated(null, controllerName, actionName, routeValues, null);
    }
    public static ApiResultCreated FromResultLocationUri(Uri locationUri)
    {
        return new ApiResultCreated(locationUri, null, null, null, null);
    }

    public Uri? LocationUri { get; }
    public string? ControllerName { get; }
    public string? ActionName { get; }
    public object? RouteValues { get; }

    [SetsRequiredMembers]
    private ApiResultCreated(Uri? locationUri, string? controllerName, string? actionName, object? routeValues, ProblemDetails? error) : base(locationUri, error)
    {
        LocationUri = locationUri;
        ControllerName = controllerName;
        ActionName = actionName;
        RouteValues = routeValues;
    }

    public override IActionResult Convert() => Error is not null
        ? ToObjectResult(this)
        : LocationUri is not null
            ? ToCreatedResult(LocationUri)
            : ToCreatedAtActionResult(ActionName, ControllerName, RouteValues);
}