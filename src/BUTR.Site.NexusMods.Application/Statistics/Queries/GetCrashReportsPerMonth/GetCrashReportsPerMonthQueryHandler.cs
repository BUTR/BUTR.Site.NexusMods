using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetCrashReportsPerMonth;

internal sealed class GetCrashReportsPerMonthQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory)
    : BaseGetCrashReportsPerDateQueryHandler<GetCrashReportsPerMonthQuery, StatisticsCrashReportsPerMonthEntity>(unitOfWorkFactory);