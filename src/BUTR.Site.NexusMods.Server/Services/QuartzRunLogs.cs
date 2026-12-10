using BUTR.Site.NexusMods.Application.Quartz.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Server.Extensions;
using BUTR.Site.NexusMods.Server.Utils.Quartz;

using Microsoft.Extensions.DependencyInjection;

using NodaTime.Extensions;

using Quartz;

using Serilog;
using Serilog.Core;
using Serilog.Events;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Services;

/// <summary>
/// The logs of the Quartz runs executing in this process. As a Serilog sink (read from DI by <c>ReadFrom.Services</c>)
/// it writes every event of a run's async flow to that run's file; a finished run's file is stored gzipped.
/// </summary>
[SingletonService<IQuartzLiveRuns, ILogEventSink>]
public sealed class QuartzRunLogs : IQuartzLiveRuns, ILogEventSink
{
    private static readonly string RunDirectory = Path.Combine(Path.GetTempPath(), "butr-quartz-runs");

    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ConcurrentDictionary<string, JobRunLog> _runs = new();

    // No ILogger here: the logger factory depends on this sink.
    public QuartzRunLogs(IServiceScopeFactory serviceScopeFactory)
    {
        _serviceScopeFactory = serviceScopeFactory;

        // Files left by a previous process belong to runs that can no longer finish.
        try
        {
            if (Directory.Exists(RunDirectory))
            {
                foreach (var file in Directory.EnumerateFiles(RunDirectory, "*.jsonl"))
                    File.Delete(file);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public IReadOnlyCollection<string> RunInstanceIds => _runs.Keys.ToArray();

    public IReadOnlyCollection<JobRunLog> Runs => _runs.Values.ToArray();

    public JobRunLog? Find(string runInstanceId) => _runs.GetValueOrDefault(runInstanceId);

    public JobRunLog Start(IJobExecutionContext context)
    {
        var run = JobRunLog.Open(RunDirectory, context.GetTenant(), context.FireInstanceId, context.FireTimeUtc);
        _runs[run.RunInstanceId] = run;
        return run;
    }

    /// <summary>Stores the finished run's log, then drops the file. The run stays live until it is stored.</summary>
    public async Task FinishAsync(JobRunLog run, CancellationToken ct)
    {
        try
        {
            var content = run.Close();

            await using var scope = _serviceScopeFactory.CreateAsyncScope().WithTenant(run.TenantId);
            var unitOfWorkFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();
            await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

            await unitOfWrite.AddOrIgnoreAsync(new QuartzExecutionOutputEntity
            {
                TenantId = run.TenantId,
                RunInstanceId = run.RunInstanceId,
                FireTimeUtc = run.FireTimeUtc.ToInstant(),
                LineCount = run.LineCount,
                IsTruncated = run.IsTruncated,
                Content = content,
            }, ct);
            await unitOfWrite.SaveChangesAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Log.Warning(e, "Could not store the log of Quartz run {RunInstanceId}", run.RunInstanceId);
        }
        finally
        {
            _runs.TryRemove(run.RunInstanceId, out _);
            run.Delete();
        }
    }

    public void Emit(LogEvent logEvent)
    {
        if (JobRunLog.Current is not { } run)
            return;

        var message = logEvent.RenderMessage(CultureInfo.InvariantCulture);
        if (logEvent.Exception is not null)
            message = $"{message}{Environment.NewLine}{logEvent.Exception}";

        var category = logEvent.Properties.TryGetValue(Constants.SourceContextPropertyName, out var source) && source is ScalarValue { Value: string name }
            ? name
            : null;

        run.Write(logEvent.Timestamp, logEvent.Level.ToString(), category, message);
    }
}
