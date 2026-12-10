using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;
using BUTR.Site.NexusMods.Server.Jobs;

using Quartz;

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Services;

[SingletonService<IDeliveryTrigger>]
internal sealed class QuartzDeliveryTrigger : IDeliveryTrigger
{
    private readonly ISchedulerFactory _schedulerFactory;

    // Jobs with a requested run that has not started yet: that run reads every row committed before the request.
    private readonly ConcurrentDictionary<JobKey, byte> _requested = new();

    public QuartzDeliveryTrigger(ISchedulerFactory schedulerFactory, IQuartzEventProviderService quartzEvents)
    {
        _schedulerFactory = schedulerFactory;
        quartzEvents.OnJobToBeExecuted += (_, e) => _requested.TryRemove(e.Args.JobDetail.Key, out byte _);
    }

    internal static JobKey JobKeyFor(DeliveryQueue queue, TenantId tenant) => queue switch
    {
        DeliveryQueue.Webhooks => QuartzConfigurationExtensions.JobKeyFor<WebhookDeliveryJob>(tenant),
        DeliveryQueue.Notifications => QuartzConfigurationExtensions.JobKeyFor<NotificationDeliveryJob>(TenantId.None),
        DeliveryQueue.EmailConfirmations => QuartzConfigurationExtensions.JobKeyFor<EmailConfirmationDeliveryJob>(TenantId.None),
        _ => throw new ArgumentOutOfRangeException(nameof(queue), queue, null),
    };

    public async Task TriggerAsync(DeliveryQueue queue, TenantId tenant, CancellationToken ct)
    {
        var jobKey = JobKeyFor(queue, tenant);
        if (!_requested.TryAdd(jobKey, 0))
            return;

        try
        {
            var scheduler = await _schedulerFactory.GetScheduler(ct);
            var trigger = TriggerBuilder.Create()
                .WithIdentity($"delivery-{Guid.NewGuid():N}", jobKey.Group)
                .ForJob(jobKey)
                .StartNow()
                .Build();
            await scheduler.ScheduleJob(trigger, ct);
        }
        catch
        {
            _requested.TryRemove(jobKey, out _);
            throw;
        }
    }
}
