using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessMods;

public sealed record ProcessModsCommand
    : IAppCommand<(int Processed, List<Exception> Exceptions, List<Exception> Deferred)>;