using BUTR.Site.NexusMods.Server.Utils.Quartz;

using Microsoft.Extensions.Options;

using Quartz;
using Quartz.Simpl;
using Quartz.Spi;

using System;

namespace BUTR.Site.NexusMods.Server.Services;

/// <summary>The container's job factory, with every job wrapped so its run log is captured.</summary>
internal sealed class LogCapturingJobFactory : MicrosoftDependencyInjectionJobFactory
{
    private readonly QuartzRunLogs _runLogs;

    public LogCapturingJobFactory(IServiceProvider serviceProvider, IOptions<QuartzOptions> options, QuartzRunLogs runLogs) : base(serviceProvider, options)
    {
        _runLogs = runLogs;
    }

    protected override IJob InstantiateJob(TriggerFiredBundle bundle, IScheduler scheduler) =>
        new LogCapturingJob(base.InstantiateJob(bundle, scheduler), _runLogs);
}
