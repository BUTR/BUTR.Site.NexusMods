using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsLastRun;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Extensions;
using BUTR.Site.NexusMods.Server.Services;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using NodaTime;

using Quartz;
using Quartz.Impl.Matchers;

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

public sealed record QuartzJobModel
{
    public required string JobId { get; init; }

    public required string Klass { get; init; }

    public string? Cron { get; init; }

    public DateTimeOffset? LastRun { get; init; }
    public DateTimeOffset? NextRun { get; init; }

    /// <summary>Running | Paused | Idle.</summary>
    public required string State { get; init; }
}

[ApiController, Route("api/v1/[controller]"), AppBearerOnlyAuthorization(Roles = ApplicationRoleNames.Administrator), TenantRequired]
public sealed class QuartzController : ApiControllerBase
{
    private readonly ISchedulerFactory _schedulerFactory;
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly IQueryDispatcher _queryDispatcher;
    private readonly ICurrentUserService _currentUserService;
    private readonly QuartzRunLogs _runLogs;

    public QuartzController(ISchedulerFactory schedulerFactory, ITenantContextAccessor tenantContextAccessor, IQueryDispatcher queryDispatcher, ICurrentUserService currentUserService, QuartzRunLogs runLogs)
    {
        _schedulerFactory = schedulerFactory;
        _tenantContextAccessor = tenantContextAccessor;
        _queryDispatcher = queryDispatcher;
        _currentUserService = currentUserService;
        _runLogs = runLogs;
    }

    private static string GlobalGroup => TenantId.None.Value.ToString(CultureInfo.InvariantCulture);
    private string TenantGroup => _tenantContextAccessor.Current.Value.ToString(CultureInfo.InvariantCulture);

    private static async Task<JobKey?> ResolveJobKeyAsync(IScheduler scheduler, string jobId, string tenantGroup, bool allowGlobal, CancellationToken ct)
    {
        var tenantKey = new JobKey(jobId, tenantGroup);
        if (await scheduler.CheckExists(tenantKey, ct))
            return tenantKey;

        if (!allowGlobal)
            return null;

        var globalKey = new JobKey(jobId, GlobalGroup);
        if (await scheduler.CheckExists(globalKey, ct))
            return globalKey;

        return null;
    }

    [HttpGet("Jobs")]
    public async Task<ApiResult<List<QuartzJobModel>?>> Jobs(CancellationToken ct)
    {
        var scheduler = await _schedulerFactory.GetScheduler(ct);

        var executing = (await scheduler.GetCurrentlyExecutingJobs(ct))
            .Select(x => x.JobDetail.Key)
            .ToHashSet();

        // A query failure is surfaced rather than coerced into "no last runs".
        var lastRunsResult = await _queryDispatcher.QueryAsync(new GetJobsLastRunQuery(), ct);
        if (lastRunsResult.IsFailure)
            return ApiOk((Result) lastRunsResult.Error!);
        var lastRuns = lastRunsResult.Value ?? new Dictionary<string, Instant>();

        var jobKeys = await scheduler.GetJobKeys(GroupMatcher<JobKey>.GroupEquals(TenantGroup), ct);
        if (_currentUserService.IsSuperAdmin)
            jobKeys = jobKeys.Concat(await scheduler.GetJobKeys(GroupMatcher<JobKey>.GroupEquals(GlobalGroup), ct)).ToHashSet();

        var models = new List<QuartzJobModel>();
        foreach (var jobKey in jobKeys.OrderBy(x => x.Name))
        {
            var detail = await scheduler.GetJobDetail(jobKey, ct);
            if (detail is null) continue;

            var triggers = await scheduler.GetTriggersOfJob(jobKey, ct);
            var states = new List<TriggerState>();
            foreach (var trigger in triggers)
                states.Add(await scheduler.GetTriggerState(trigger.Key, ct));

            var state = executing.Contains(jobKey) ? "Running"
                : states.Count > 0 && states.All(x => x == TriggerState.Paused) ? "Paused"
                : "Idle";

            models.Add(new QuartzJobModel
            {
                JobId = jobKey.Name,
                Klass = detail.JobType.Name,
                Cron = triggers.OfType<ICronTrigger>().Select(x => x.CronExpressionString).FirstOrDefault(),
                LastRun = lastRuns.TryGetValue(jobKey.Name, out var last) ? last.ToDateTimeOffset() : null,
                NextRun = triggers.Select(x => x.GetNextFireTimeUtc()).Where(x => x is not null).DefaultIfEmpty(null).Min(),
                State = state,
            });
        }

        return ApiOk<List<QuartzJobModel>?>(models);
    }

    /// <summary>The run instance ids executing now; an unfinished execution not listed here was interrupted.</summary>
    [HttpGet("Executing")]
    public ApiResult<List<string>?> Executing()
    {
        var tenant = _tenantContextAccessor.Current;
        var includeGlobal = _currentUserService.IsSuperAdmin;
        var runs = _runLogs.Runs
            .Where(x => x.TenantId == tenant || (includeGlobal && x.TenantId == TenantId.None))
            .Select(x => x.RunInstanceId)
            .ToList();
        return ApiOk<List<string>?>(runs);
    }

    [HttpPost("Jobs/Pause")]
    public async Task<ApiResult> PauseJob(
        [FromQuery, Required] string jobId, CancellationToken ct)
    {
        var scheduler = await _schedulerFactory.GetScheduler(ct);
        if (await ResolveJobKeyAsync(scheduler, jobId, TenantGroup, _currentUserService.IsSuperAdmin, ct) is not { } jobKey)
            return ApiBadRequest($"Job '{jobId}' not found.");
        await scheduler.PauseJob(jobKey, ct);
        return ApiOk(Result.Success());
    }

    [HttpPost("Jobs/Resume")]
    public async Task<ApiResult> ResumeJob(
        [FromQuery, Required] string jobId, CancellationToken ct)
    {
        var scheduler = await _schedulerFactory.GetScheduler(ct);
        if (await ResolveJobKeyAsync(scheduler, jobId, TenantGroup, _currentUserService.IsSuperAdmin, ct) is not { } jobKey)
            return ApiBadRequest($"Job '{jobId}' not found.");
        await scheduler.ResumeJob(jobKey, ct);
        return ApiOk(Result.Success());
    }

    [HttpPost("Triggers")]
    public async Task<ApiResult<DateTimeOffset>> AddTriggerAsync(
        [FromQuery, Required] string jobId, CancellationToken ct)
    {
        var userId = HttpContext.GetUserId();

        var scheduler = await _schedulerFactory.GetScheduler(ct);
        if (await ResolveJobKeyAsync(scheduler, jobId, TenantGroup, _currentUserService.IsSuperAdmin, ct) is not { } jobKey)
        {
            Result<DateTimeOffset> notFound = new NotFoundException($"Job '{jobId}' not found.");
            return ApiResult<DateTimeOffset>.FromResult(HttpContext, notFound);
        }

        var trigger = TriggerBuilder.Create()
            .WithIdentity($"Manual:{jobId}:{userId}:{Guid.NewGuid():N}", jobKey.Group)
            .ForJob(jobKey)
            .StartNow()
            .Build();

        var startTime = await scheduler.ScheduleJob(trigger, ct);
        return ApiOk(startTime);
    }
}