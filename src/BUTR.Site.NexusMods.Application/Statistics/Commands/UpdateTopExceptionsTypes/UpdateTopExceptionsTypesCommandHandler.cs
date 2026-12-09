using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateTopExceptionsTypes;

internal sealed class UpdateTopExceptionsTypesCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<UpdateTopExceptionsTypesCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateTopExceptionsTypesCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var statistics = await unitOfWrite.Query<CrashReportToExceptionTypeEntity>()
            .GroupBy(x => x.CrashReportId)
            .Select(g => g.OrderByDescending(e => e.OrderIndex).Select(e => e.ExceptionTypeId).First())
            .GroupBy(exceptionTypeId => exceptionTypeId)
            .Select(g => new StatisticsTopExceptionsTypeEntity
            {
                TenantId = tenant,
                ExceptionTypeId = g.Key,
                ExceptionCount = g.Count(),
            }).ToListAsync(ct);

        return await unitOfWrite.ReplaceAllAsync(x => true, statistics, ct);
    }
}