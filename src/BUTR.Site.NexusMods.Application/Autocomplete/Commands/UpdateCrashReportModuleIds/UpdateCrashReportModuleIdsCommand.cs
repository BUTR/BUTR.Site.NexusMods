using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportModuleIds;

public sealed record UpdateCrashReportModuleIdsCommand
    : IAppCommand<int>;