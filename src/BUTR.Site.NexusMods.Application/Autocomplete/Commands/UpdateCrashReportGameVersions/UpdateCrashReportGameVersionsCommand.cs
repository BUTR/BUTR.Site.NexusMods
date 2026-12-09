using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportGameVersions;

public sealed record UpdateCrashReportGameVersionsCommand
    : IAppCommand<int>;