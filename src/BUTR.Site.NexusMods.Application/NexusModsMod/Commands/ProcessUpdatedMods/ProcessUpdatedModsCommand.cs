using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessUpdatedMods;

public sealed record ProcessUpdatedModsCommand
    : IAppCommand<(int Processed, List<Exception> Exceptions, List<Exception> Deferred, int UpdatesStoredWithinDay, int UpdatedWithinDay, int NewUpdates)>;