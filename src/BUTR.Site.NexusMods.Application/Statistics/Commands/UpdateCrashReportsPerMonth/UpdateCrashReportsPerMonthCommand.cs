using BUTR.Site.NexusMods.Application.Commands;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateCrashReportsPerMonth;

public sealed record UpdateCrashReportsPerMonthCommand(
    LocalDate Month) : IAppCommand<int>;