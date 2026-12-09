using BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;
using BUTR.Site.NexusMods.Server.Utils.BindingSources;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]/[action]"), AllowAnonymous, TenantRequired]
public sealed class ModsAnalyzerController : ApiControllerBase
{
    [HttpPost]
    [ResponseCache(Duration = 60 * 60 * 2)]
    public async Task<ActionResult<CompatibilityScoreModel?>> CompatibilityScore(
        [FromBody] CompatibilityScoreRequest crashReport, [BindTenant] TenantId tenant,
        [FromServices] IServiceProvider serviceProvider, CancellationToken ct)
    {
        var crashReportDiagnosticService = serviceProvider.GetKeyedService<ICrashReportDiagnosticService>(tenant);
        if (crashReportDiagnosticService == null)
        {
            return Ok(new CompatibilityScoreModel
            {
                Modules = [],
            });
        }

        return Ok(await crashReportDiagnosticService.GetCompatibilityScoreAsync(crashReport, ct));
    }

    // Route used by released clients; same request and response shape.
    [HttpPost("~/api/v1/mods-analyzer/compatibility-scores"), ApiExplorerSettings(IgnoreApi = true)]
    [ResponseCache(Duration = 60 * 60 * 2)]
    public Task<ActionResult<CompatibilityScoreModel?>> CompatibilityScoresLegacy(
        [FromBody] CompatibilityScoreRequest crashReport, [BindTenant] TenantId tenant,
        [FromServices] IServiceProvider serviceProvider, CancellationToken ct) =>
        CompatibilityScore(crashReport, tenant, serviceProvider, ct);
}