using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReport;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AllowAnonymous]
public sealed class ReportsController(IQueryDispatcher queryDispatcher, ITenantContextAccessor tenantContextAccessor) : ApiControllerBase
{
    // A browser link cannot send the Tenant header, so a public tenant may come from the 'tenant' query instead.
    [HttpGet("{id}.html")]
    [Produces("text/html")]
    public async Task<ActionResult<string?>> GetAllAsync(
        [FromRoute] CrashReportFileId id, [FromQuery] byte? tenant, CancellationToken ct)
    {
        if (!IsFileIdShape(id.Value))
            return NotFound();

        if (Request.Query.TryGetValue("tenant", out var rawTenant) && !IsTenantQueryShape(rawTenant))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid tenant",
                detail: "The 'tenant' query parameter must be a single tenant number.");

        var resolved = ResolveTenant(Request.Headers.ContainsKey("Tenant") ? HttpContext.GetTenant() : null, tenant);
        if (resolved.StatusCode is { } statusCode)
            return Problem(statusCode: statusCode, title: "Invalid tenant",
                detail: "Send the 'Tenant' header, or a public tenant in the 'tenant' query parameter.");

        tenantContextAccessor.Current = resolved.Tenant;

        var result = await queryDispatcher.QueryAsync(new GetCrashReportQuery(id), ct);
        if (result.IsFailure || string.IsNullOrEmpty(result.Value))
            return NotFound();

        // The report is authored by whoever uploaded it: render it in an opaque origin that cannot reach the API's.
        Response.Headers.ContentSecurityPolicy = ReportContentSecurityPolicy;
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return Content(result.Value, "text/html");
    }

    // The crash reporter's HTML loads Prism and pako from jsDelivr.
    internal const string ReportContentSecurityPolicy =
        "sandbox allow-scripts allow-downloads; default-src 'none'; script-src 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "style-src 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "img-src data: blob:; font-src data:; media-src data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    internal static bool IsFileIdShape(string id) => id.Length > 0 && id.All(char.IsAsciiLetterOrDigit);

    // Model binding accepts trailing NULs ("1%00") and silently takes the first of repeated values.
    internal static bool IsTenantQueryShape(StringValues raw) =>
        raw.Count == 1 && raw[0] is { Length: > 0 and <= 3 } value && value.All(char.IsAsciiDigit);

    // The header path keeps TenantAccessMiddleware's staff check; the query path has no tenant role, so it is public only.
    internal static (TenantId Tenant, int? StatusCode) ResolveTenant(TenantId? header, byte? query)
    {
        if (header is { } fromHeader)
            return TenantId.Values.Contains(fromHeader) ? (fromHeader, null) : (TenantId.None, StatusCodes.Status400BadRequest);

        if (query is null)
            return (TenantId.None, StatusCodes.Status400BadRequest);

        var fromQuery = TenantId.FromTenant(query.Value);
        if (fromQuery == TenantId.None)
            return (TenantId.None, StatusCodes.Status400BadRequest);

        return fromQuery.IsPublic() ? (fromQuery, null) : (TenantId.None, StatusCodes.Status403Forbidden);
    }
}
