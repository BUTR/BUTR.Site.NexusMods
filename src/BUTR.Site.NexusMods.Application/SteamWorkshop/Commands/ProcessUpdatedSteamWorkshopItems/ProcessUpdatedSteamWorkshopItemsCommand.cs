using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessUpdatedSteamWorkshopItems;

public sealed record ProcessUpdatedSteamWorkshopItemsCommand
    : IAppCommand<(int Processed, List<Exception> Exceptions)>;