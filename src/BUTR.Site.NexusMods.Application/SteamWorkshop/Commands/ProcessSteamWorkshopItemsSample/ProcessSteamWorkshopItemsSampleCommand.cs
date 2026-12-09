using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessSteamWorkshopItemsSample;

public sealed record ProcessSteamWorkshopItemsSampleCommand(int Limit)
    : IAppCommand<(int Processed, List<Exception> Exceptions)>;