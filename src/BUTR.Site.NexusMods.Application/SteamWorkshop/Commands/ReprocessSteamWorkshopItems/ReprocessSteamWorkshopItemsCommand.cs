using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ReprocessSteamWorkshopItems;

public sealed record ReprocessSteamWorkshopItemsCommand
    : IAppCommand<(int Processed, List<Exception> Exceptions)>;