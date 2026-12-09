using BUTR.Site.NexusMods.Domain.Primitives;

using Quartz;

using System;
using System.Collections.Generic;
using System.Globalization;

namespace BUTR.Site.NexusMods.Server.Extensions;

internal static class QuartzConfigurationExtensions
{
    // Jobs are tenant-scoped: one job instance per tenant, keyed by JobKey.Group = tenant id.
    // The executing job reads its tenant via GetTenant(); the execution log records the same group.
    private static string Group(TenantId tenant) => tenant.Value.ToString(CultureInfo.InvariantCulture);

    public static JobKey JobKeyFor<TJob>(TenantId tenant) where TJob : IJob => new(typeof(TJob).Name, Group(tenant));

    public static TenantId GetTenant(this IJobExecutionContext context) =>
        byte.TryParse(context.JobDetail.Key.Group, out var tenant) ? TenantId.From(tenant) : TenantId.None;

    // A trigger with no real schedule: parked far in the future so the job is registered but never fires
    // on its own. Used for jobs that are only ever run manually from the Quartz admin.
    private static void Idle(ITriggerConfigurator trigger) => trigger.StartAt(DateTimeOffset.MaxValue);

    // Registers a job (and its trigger) once per tenant in the given set, applying the shared identity
    // conventions; the trigger's schedule is left to the caller. Global jobs pass [TenantId.None].
    private static void AddJobForTenants<TJob>(
        IServiceCollectionQuartzConfigurator quartzConfigurator,
        IEnumerable<TenantId> tenants,
        Action<ITriggerConfigurator> configureTrigger) where TJob : IJob
    {
        var jobName = typeof(TJob).Name;
        foreach (var tenant in tenants)
        {
            var jobKey = JobKeyFor<TJob>(tenant);
            quartzConfigurator.AddJob<TJob>(opt => opt.WithIdentity(jobKey));
            quartzConfigurator.AddTrigger(opt =>
            {
                opt.ForJob(jobKey).WithIdentity($"trigger-{jobName}-{Group(tenant)}");
                configureTrigger(opt);
            });
        }
    }

    extension(IServiceCollectionQuartzConfigurator quartzConfigurator)
    {
        public void AddJob<TJob>(CronScheduleBuilder cronScheduleBuilder) where TJob : IJob =>
            AddJobForTenants<TJob>(quartzConfigurator, TenantId.Values, trigger =>
            {
#if !DEBUG
                trigger.WithCronSchedule(cronScheduleBuilder);
#else
                trigger.StartAt(DateTimeOffset.MaxValue);
#endif
            });

        // A tenant-agnostic job: a single instance under TenantId.None, not fanned out per tenant.
        // Used for work over data that has no tenant column (e.g. integration credentials).
        public void AddGlobalJob<TJob>(CronScheduleBuilder cronScheduleBuilder) where TJob : IJob =>
            AddJobForTenants<TJob>(quartzConfigurator, [TenantId.None], trigger =>
            {
#if !DEBUG
                trigger.WithCronSchedule(cronScheduleBuilder);
#else
                trigger.StartAt(DateTimeOffset.MaxValue);
#endif
            });

        // Tenant-agnostic counterpart of AddJob<TJob>(): registered but idle, triggered manually.
        public void AddGlobalJob<TJob>() where TJob : IJob =>
            AddJobForTenants<TJob>(quartzConfigurator, [TenantId.None], Idle);

        public void AddJobAtStartup<TJob>() where TJob : IJob =>
            AddJobForTenants<TJob>(quartzConfigurator, TenantId.Values, trigger =>
            {
#if !DEBUG
                trigger.StartNow();
#else
                trigger.StartAt(DateTimeOffset.MaxValue);
#endif
            });

        // Tenant-agnostic counterpart of AddJobAtStartup<TJob>(): a single TenantId.None instance run once at boot.
        public void AddGlobalJobAtStartup<TJob>() where TJob : IJob =>
            AddJobForTenants<TJob>(quartzConfigurator, [TenantId.None], trigger =>
            {
#if !DEBUG
                trigger.StartNow();
#else
                trigger.StartAt(DateTimeOffset.MaxValue);
#endif
            });

        public void AddJob<TJob>() where TJob : IJob =>
            AddJobForTenants<TJob>(quartzConfigurator, TenantId.Values, Idle);
    }
}