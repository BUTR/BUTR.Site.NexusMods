using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessSteamWorkshopItems;

public sealed record ProcessSteamWorkshopItemsCommand
    : IAppCommand<(int Processed, List<Exception> Exceptions)>;