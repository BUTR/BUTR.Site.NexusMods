using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessModsSample;

public sealed record ProcessModsSampleCommand(int Limit)
    : IAppCommand<(int Processed, List<Exception> Exceptions)>;