using BUTR.Site.NexusMods.Server.Models.Quartz;

using Quartz;

using System;

namespace BUTR.Site.NexusMods.Server.Services;

internal interface IQuartzEventProviderService : IJobListener, ITriggerListener
{
    event EventHandler<QuartzEventArgs<IJobExecutionContext>>? OnJobToBeExecuted;
    event EventHandler<QuartzEventArgs<IJobExecutionContext>>? OnJobExecutionVetoed;
    event EventHandler<JobWasExecutedEventArgs>? OnJobWasExecuted;
    event EventHandler<TriggerEventArgs>? OnTriggerComplete;
    event EventHandler<TriggerEventArgs>? OnTriggerFired;
}