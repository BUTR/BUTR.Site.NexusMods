using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetCrashReportsPerDay;

internal sealed class GetCrashReportsPerDayQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory)
    : BaseGetCrashReportsPerDateQueryHandler<GetCrashReportsPerDayQuery, StatisticsCrashReportsPerDayEntity>(unitOfWorkFactory);