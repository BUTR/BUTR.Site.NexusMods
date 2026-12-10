using BUTR.Site.NexusMods.Application.CrashReport.Commands.DeleteCrashReportView;
using BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroup;
using BUTR.Site.NexusMods.Application.CrashReport.Commands.SaveCrashReportView;
using BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPagingStream;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportStats;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportViews;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Mvc;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantRequired]
public sealed class CrashReportsController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPatch]
    public async Task<ApiResult> UpdateAsync(
        [FromBody] UpdateCrashReportCommand crashReportCommand, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(crashReportCommand, ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResultPaging<UserCrashReportModel>?> Paginated(
        [FromQuery] GetCrashReportsPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResult<CrashReportStatsModel?>> Stats(CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetCrashReportStatsQuery(), ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResultPaging<CrashReportGroupModel>?> Grouped(
        [FromQuery] GetCrashReportsGroupedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpPatch("[action]")]
    public async Task<ApiResult> GroupResolve(
        [FromBody] ResolveCrashReportGroupCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpGet("Views")]
    public async Task<ApiResult<List<CrashReportSavedViewModel>?>> Views(CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetCrashReportViewsQuery(), ct));
    }

    [HttpPost("Views")]
    public async Task<ApiResult> SaveView(
        [FromBody] SaveCrashReportViewCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete("Views/{viewId:crashReportViewId}")]
    public async Task<ApiResult> DeleteView([FromRoute] CrashReportSavedViewId viewId, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new DeleteCrashReportViewCommand(viewId), ct));
    }
}