using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateInvolvedModules;

public sealed record UpdateInvolvedModulesCommand
    : IAppCommand<int>;