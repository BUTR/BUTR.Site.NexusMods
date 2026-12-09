using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Entities.Json;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Server.Extensions;
using BUTR.Site.NexusMods.Server.Models.Quartz;
using BUTR.Site.NexusMods.Server.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NodaTime.Extensions;

using Quartz;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.BackgroundServices;

[HostedService]
internal sealed class QuartzListenerBackgroundService : BackgroundService
{
    private const int RESULT_MAX_LENGTH = 8000;
    private const int MAX_BATCH_SIZE = 50;

    private readonly ILogger _logger;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IQuartzEventProviderService _quartzEventProviderService;
    private readonly Channel<Func<IUnitOfWorkFactory, CancellationToken, ValueTask>> _taskQueue;

    public QuartzListenerBackgroundService(ILogger<QuartzListenerBackgroundService> logger, IServiceScopeFactory serviceScopeFactory, IQuartzEventProviderService quartzEventProviderService)
    {
        _logger = logger;
        _serviceScopeFactory = serviceScopeFactory;
        _quartzEventProviderService = quartzEventProviderService;
        _taskQueue = Channel.CreateBounded<Func<IUnitOfWorkFactory, CancellationToken, ValueTask>>(new BoundedChannelOptions(capacity: 1024)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
        });

        _quartzEventProviderService.OnJobToBeExecuted += OnJobToBeExecuted;
        _quartzEventProviderService.OnJobWasExecuted += OnJobWasExecuted;
        _quartzEventProviderService.OnJobExecutionVetoed += OnJobExecutionVetoed;
    }

    public override void Dispose()
    {
        _quartzEventProviderService.OnJobToBeExecuted -= OnJobToBeExecuted;
        _quartzEventProviderService.OnJobWasExecuted -= OnJobWasExecuted;
        _quartzEventProviderService.OnJobExecutionVetoed -= OnJobExecutionVetoed;

        base.Dispose();
    }

    private void OnJobToBeExecuted(object? s, QuartzEventArgs<IJobExecutionContext> e)
    {
        QueueUpsertTask(CreateScheduleJobLogEntry(e.Args));
    }

    private void OnJobWasExecuted(object? s, JobWasExecutedEventArgs e)
    {
        QueueUpsertTask(CreateScheduleJobLogEntry(e.JobExecutionContext, e.JobException, true));
    }

    private void OnJobExecutionVetoed(object? s, QuartzEventArgs<IJobExecutionContext> e)
    {
        var entry = CreateScheduleJobLogEntry(e.Args, defaultIsSuccess: false);
        entry.IsVetoed = true;
        QueueUpsertTask(entry);
    }


    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
            await ProcessTaskAsync(ct);
    }

    private async Task ProcessTaskAsync(CancellationToken ct)
    {
        var batch = await GetBatchAsync(ct);
        _logger.LogInformation("Processing batch of {Count}", batch.Count);

        // Scope per batch: it tracks every transient unit of write resolved from it until disposed.
        await using var scope = _serviceScopeFactory.CreateAsyncScope().WithTenant(TenantId.None);
        var unitOfWorkFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();

        // Isolate each work item: one failing log write must not drop the rest of the batch.
        foreach (var workItem in batch)
        {
            try
            {
                await workItem(unitOfWorkFactory, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break; // normal on shutdown
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error executing a Quartz execution-log work item; continuing with the batch");
            }
        }
    }

    private void QueueUpsertTask(QuartzExecutionLogEntity log) => QueueTask(async (unitOfWorkFactory, ct) =>
    {
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await unitOfWrite.AddOrUpdateAsync(log, (db, ins) => new QuartzExecutionLogEntity
            {
                RunInstanceId = db.RunInstanceId,
                JobName = db.JobName,
                JobGroup = db.JobGroup,
                TriggerName = db.TriggerName,
                TriggerGroup = db.TriggerGroup,
                FireTimeUtc = db.FireTimeUtc,

                TenantId = ins.TenantId,
                IsSuccess = ins.IsSuccess,
                IsException = ins.IsException,
                IsVetoed = ins.IsVetoed,
                ErrorMessage = ins.ErrorMessage,
                ExecutionLogDetail = ins.ExecutionLogDetail,
                Result = ins.Result,
                ReturnCode = ins.ReturnCode,
                JobRunTime = ins.JobRunTime,
                RetryCount = ins.RetryCount,
                ScheduleFireTimeUtc = ins.ScheduleFireTimeUtc,
            }, ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
    });


    private void QueueTask(Func<IUnitOfWorkFactory, CancellationToken, ValueTask> task)
    {
        // Producers are synchronous Quartz listener callbacks and cannot await backpressure. When the bounded queue is
        // full (DB writer stalled) the best-effort log entry is dropped with a warning; throwing would propagate into
        // Quartz's listener pipeline and disrupt jobs.
        if (!_taskQueue.Writer.TryWrite(task))
            _logger.LogWarning("Quartz execution-log queue is full; dropping a log entry.");
    }

    private async Task<List<Func<IUnitOfWorkFactory, CancellationToken, ValueTask>>> GetBatchAsync(CancellationToken ct)
    {
        // Blocks until at least one item is available or the token is cancelled.
        var first = await _taskQueue.Reader.ReadAsync(ct);

        var batch = new List<Func<IUnitOfWorkFactory, CancellationToken, ValueTask>>(MAX_BATCH_SIZE)
        {
            first,
        };

        while (batch.Count < MAX_BATCH_SIZE && _taskQueue.Reader.TryRead(out var next))
            batch.Add(next);

        return batch;
    }

    private static QuartzExecutionLogEntity CreateScheduleJobLogEntry(IJobExecutionContext context, JobExecutionException? jobException = null, bool? defaultIsSuccess = null)
    {
        var result = context.Result != null ? Convert.ToString(context.Result, CultureInfo.InvariantCulture) : null;
        var isSuccess = jobException == null ? context.GetIsSuccess() ?? defaultIsSuccess : false;

        var logDetail = new QuartzExecutionLogDetailModel
        {
            ExecutionDetails = context.GetExecutionDetails(),

            ErrorCode = jobException?.HResult,
            ErrorStackTrace = jobException?.ToString(),
            ErrorHelpLink = jobException?.HelpLink,
        };

        var log = new QuartzExecutionLogEntity
        {
            TenantId = context.GetTenant(),
            RunInstanceId = context.FireInstanceId,
            JobName = context.JobDetail.Key.Name,
            JobGroup = context.JobDetail.Key.Group,
            TriggerName = context.Trigger.Key.Name,
            TriggerGroup = context.Trigger.Key.Group,
            FireTimeUtc = context.FireTimeUtc.ToInstant(),
            JobRunTime = context.JobRunTime.ToDuration(),

            ScheduleFireTimeUtc = context.ScheduledFireTimeUtc?.ToInstant(),

            RetryCount = context.RefireCount,

            IsSuccess = isSuccess,
            IsException = jobException == null ? !isSuccess : true,
            IsVetoed = null,

            ErrorMessage = jobException?.GetBaseException().Message,
            ExecutionLogDetail = logDetail,
            Result = result?.Substring(0, Math.Min(result.Length, RESULT_MAX_LENGTH)),
            ReturnCode = context.GetReturnCode() ?? jobException?.HResult.ToString(),
        };

        return log;
    }
}