using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetTopExceptions;

internal sealed class GetTopExceptionsQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppQueryHandler<GetTopExceptionsQuery, TopExceptionsModel?>
{
    public async ValueTask<Result<TopExceptionsModel?>> Handle(GetTopExceptionsQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        List<(ExceptionTypeId Type, long Count)> counts;
        if (query.Days is { } days)
        {
            counts = await ComputeLiveAsync(unitOfRead, timeProvider.GetCurrentInstant() - Duration.FromDays(days), ct);
        }
        else
        {
            counts = (await unitOfRead.Query<StatisticsTopExceptionsTypeEntity>()
                    .Select(x => new { Type = x.ExceptionTypeId, Count = (long) x.ExceptionCount })
                    .ToListAsync(ct))
                .Select(x => (x.Type, x.Count))
                .ToList();

            if (counts.Count == 0)
                counts = await ComputeLiveAsync(unitOfRead, null, ct);
        }

        var total = counts.Sum(x => x.Count);
        if (total == 0)
            return new TopExceptionsModel { Total = 0, Items = [] };

        return new TopExceptionsModel
        {
            Total = total,
            Items = counts
                .OrderByDescending(x => x.Count)
                .Select(x => new TopExceptionsGroupModel(x.Type, x.Count, x.Count * 100m / total))
                .ToArray(),
        };
    }

    private static async Task<List<(ExceptionTypeId Type, long Count)>> ComputeLiveAsync(IUnitOfRead unitOfRead, Instant? cutoff, CancellationToken ct)
    {
        var reports = unitOfRead.Query<CrashReportToExceptionTypeEntity>();
        if (cutoff is { } instant)
            reports = reports.Where(x => x.CrashReport!.CreatedAt >= instant);

        return (await reports
                .GroupBy(x => x.CrashReportId)
                .Select(g => g.OrderByDescending(e => e.OrderIndex).Select(e => e.ExceptionTypeId).First())
                .GroupBy(exceptionTypeId => exceptionTypeId)
                .Select(g => new { Type = g.Key, Count = g.LongCount() })
                .ToListAsync(ct))
            .Select(x => (x.Type, x.Count))
            .ToList();
    }
}