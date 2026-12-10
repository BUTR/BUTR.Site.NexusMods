using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Quartz.Commands.RemoveJob;
using BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobExecution;
using BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobOutput;
using BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsPaginated;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Services;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils.Quartz;

using Microsoft.AspNetCore.Mvc;

using NodaTime.Extensions;

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

public sealed record QuartzJobOutputModel
{
    public required List<JobRunLogLine> Lines { get; init; }

    /// <summary>The run still writes its log: ask again with the last line number.</summary>
    public required bool IsLive { get; init; }

    /// <summary>The run logged more than is kept.</summary>
    public required bool IsTruncated { get; init; }
}

[ApiController, Route("api/v1/[controller]"), AppBearerOnlyAuthorization(Roles = ApplicationRoleNames.Administrator), TenantRequired]
public sealed class QuartzJobController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher, QuartzRunLogs runLogs) : ApiControllerBase
{
    private const int MaxLinesPerRead = 2_000;

    [HttpDelete]
    public async Task<ApiResult> RemoveJobAsync(
        [FromQuery] RemoveJobCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));

    }

    [HttpGet("[action]")]
    public async Task<ApiResultPaging<QuartzExecutionLogEntity>> Paginated(
        [FromQuery] GetJobsPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet("{logId:int}")]
    public async Task<ApiResult<QuartzExecutionLogEntity?>> ExecutionAsync(
        int logId, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetJobExecutionQuery(logId), ct));
    }

    /// <summary>The run's log lines after <paramref name="after"/>: read from its file while it runs, then from the stored copy.</summary>
    [HttpGet("{logId:int}/Output")]
    public async Task<ApiResult<QuartzJobOutputModel?>> OutputAsync(
        int logId, [FromQuery, Range(0, int.MaxValue)] int after, CancellationToken ct)
    {
        var executionResult = await queryDispatcher.QueryAsync(new GetJobExecutionQuery(logId), ct);
        if (executionResult.IsFailure)
            return ApiOk((Result) executionResult.Error!);
        var execution = executionResult.Value!;

        // Run instance ids restart with the scheduler; the stored fire time keeps microseconds only.
        if (runLogs.Find(execution.RunInstanceId) is { } run && Math.Abs((run.FireTimeUtc.ToInstant() - execution.FireTimeUtc).TotalTicks) < 10)
        {
            return ApiOk<QuartzJobOutputModel?>(new QuartzJobOutputModel
            {
                Lines = run.ReadLive(after, MaxLinesPerRead),
                IsLive = true,
                IsTruncated = run.IsTruncated,
            });
        }

        var outputResult = await queryDispatcher.QueryAsync(new GetJobOutputQuery(execution.RunInstanceId, execution.FireTimeUtc), ct);
        if (outputResult.IsFailure)
            return ApiOk((Result) outputResult.Error!);

        return ApiOk<QuartzJobOutputModel?>(outputResult.Value is { } output
            ? new QuartzJobOutputModel
            {
                Lines = JobRunLog.ReadStored(output.Content, after, MaxLinesPerRead),
                IsLive = false,
                IsTruncated = output.IsTruncated,
            }
            // Runs from before logs were kept, and interrupted ones, have none.
            : new QuartzJobOutputModel
            {
                Lines = [],
                IsLive = false,
                IsTruncated = false,
            });
    }
}
