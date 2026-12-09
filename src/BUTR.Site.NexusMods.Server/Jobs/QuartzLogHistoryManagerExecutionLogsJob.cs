using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using NodaTime;

using Quartz;

using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

internal sealed class QuartzLogHistoryManagerExecutionLogsJob : IJob
{
    private readonly IServiceScopeFactory _serviceScopeFactory;

    public QuartzLogHistoryManagerExecutionLogsJob(IServiceScopeFactory serviceScopeFactory)
    {
        _serviceScopeFactory = serviceScopeFactory;
    }

    public async Task Execute(IJobExecutionContext context)
    {
        var tenant = context.GetTenant();
        await using var scope = _serviceScopeFactory.CreateAsyncScope().WithTenant(tenant);

        var unitOfWorkFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var cutoff = SystemClock.Instance.GetCurrentInstant() - Duration.FromDays(30);
        var count = await unitOfWrite.RemoveWhereAsync(
            (QuartzExecutionLogEntity x) => x.TenantId == tenant && x.DateAddedUtc < cutoff,
            context.CancellationToken);
        var outputs = await unitOfWrite.RemoveWhereAsync(
            (QuartzExecutionOutputEntity x) => x.TenantId == tenant && x.DateAddedUtc < cutoff,
            context.CancellationToken);

        await unitOfWrite.SaveChangesAsync(context.CancellationToken);

        context.Result = $"Deleted {count} execution logs and {outputs} run outputs";
        context.SetIsSuccess(true);
    }
}