using BUTR.Site.NexusMods.Server.Services;

using Quartz;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils.Quartz;

/// <summary>Runs a job with its run log as <see cref="JobRunLog.Current"/>; the factory returns the wrapped job.</summary>
internal sealed class LogCapturingJob : IJob, IJobWrapper
{
    private readonly IJob _inner;
    private readonly QuartzRunLogs _runLogs;

    public LogCapturingJob(IJob inner, QuartzRunLogs runLogs)
    {
        _inner = inner;
        _runLogs = runLogs;
    }

    public IJob Target => _inner;

    public async Task Execute(IJobExecutionContext context)
    {
        var run = _runLogs.Start(context);
        try
        {
            JobRunLog.Current = run;
            await _inner.Execute(context);
        }
        finally
        {
            // Storing the log must not log into it.
            JobRunLog.Current = null;
            await _runLogs.FinishAsync(run, CancellationToken.None);
        }
    }
}
