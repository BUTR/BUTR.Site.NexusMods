using Microsoft.AspNetCore.Mvc.ActionConstraints;

using System;

namespace BUTR.Site.NexusMods.Server.Utils.Routing;

/// <summary>
/// Selects the action only when the query string lacks <paramref name="name"/>; on a shared route it is preferred
/// over an unconstrained action.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class QueryParameterAbsentAttribute(string name) : Attribute, IActionConstraint
{
    public int Order => 0;

    public bool Accept(ActionConstraintContext context) =>
        !context.RouteContext.HttpContext.Request.Query.ContainsKey(name);
}
