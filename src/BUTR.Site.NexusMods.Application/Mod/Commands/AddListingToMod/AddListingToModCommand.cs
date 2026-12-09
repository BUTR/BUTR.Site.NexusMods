using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddListingToMod;

public sealed record AddListingToModCommand(ModId ModId, ModProviderType Provider, ModProviderModId ProviderModId) : IAppCommand;