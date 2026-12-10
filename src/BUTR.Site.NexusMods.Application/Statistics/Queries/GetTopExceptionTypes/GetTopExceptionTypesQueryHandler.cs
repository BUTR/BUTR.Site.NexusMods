using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;


namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetTopExceptionTypes;

internal sealed class GetTopExceptionTypesQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetTopExceptionTypesQuery, List<TopExceptionsEntryModel>>
{
    public async ValueTask<Result<List<TopExceptionsEntryModel>?>> Handle(GetTopExceptionTypesQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var baseQ = unitOfRead.Query<StatisticsTopExceptionsTypeEntity>()
            .Select(x => new { x.ExceptionTypeId, x.ExceptionCount });

        var total = await baseQ.SumAsync(x => x.ExceptionCount, ct);
        if (total == 0)
            return new List<TopExceptionsEntryModel>();

        var result = await baseQ
            .Select(x => new
            {
                x.ExceptionTypeId,
                Percentage = ((decimal) x.ExceptionCount * 100m) / total,
            })
            .OrderByDescending(x => x.Percentage)
            .AsAsyncEnumerable()
            .Select(x => new TopExceptionsEntryModel(x.ExceptionTypeId, x.Percentage))
            .ToListAsync(ct);
        return result;
    }
}