using BUTR.Site.NexusMods.Application.Commands;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateCrashReportsPerDay;

public sealed record UpdateCrashReportsPerDayCommand(
    LocalDate Day) : IAppCommand<int>;