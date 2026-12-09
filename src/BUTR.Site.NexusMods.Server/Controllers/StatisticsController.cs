using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Application.Statistics.Queries.GetCrashReportsPerDay;
using BUTR.Site.NexusMods.Application.Statistics.Queries.GetCrashReportsPerMonth;
using BUTR.Site.NexusMods.Application.Statistics.Queries.GetInvolvedModules;
using BUTR.Site.NexusMods.Application.Statistics.Queries.GetTopExceptions;
using BUTR.Site.NexusMods.Application.Statistics.Queries.GetTopExceptionTypes;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]/[action]"), AppAuthorization, TenantRequired]
public sealed class StatisticsController(IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResult<List<TopExceptionsEntryModel>?>> TopExceptionsTypes(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetTopExceptionTypesQuery(), ct));
    }

    [HttpGet]
    public async Task<ApiResult<TopExceptionsModel?>> TopExceptions(
        [FromQuery] GetTopExceptionsQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<StatisticsInvolvedModuleScoresForGameVersionModel>?>> InvolvedModules(
        [FromQuery] GetInvolvedModulesQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<StatisticsCrashReportsPerDateModel>?>> CrashReportsPerDay(
        [FromQuery] GetCrashReportsPerDayQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<StatisticsCrashReportsPerDateModel>?>> CrashReportsPerMonth(
        [FromQuery] GetCrashReportsPerMonthQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}