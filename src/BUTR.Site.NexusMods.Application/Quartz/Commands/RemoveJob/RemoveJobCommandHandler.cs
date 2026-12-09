using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.Quartz.Commands.RemoveJob;

internal sealed class RemoveJobCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<RemoveJobCommand>
{
    public async ValueTask<Result> Handle(RemoveJobCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(tenant);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await unitOfWrite.RemoveWhereAsync((QuartzExecutionLogEntity x) =>
                x.TenantId == tenant && x.LogId == command.JobId, ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}