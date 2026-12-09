using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetCrashReportsPerMonth;

public sealed record GetCrashReportsPerMonthQuery(
    LocalDate From,
    LocalDate To,
    ModProviderType ModProviderType,
    string[]? ModIds,
    string[]? GameVersions,
    string[]? ModuleIds,
    string[]? ModuleVersions) : IAppQuery<List<StatisticsCrashReportsPerDateModel>>, IStatisticsCrashReportsPerDateQuery;