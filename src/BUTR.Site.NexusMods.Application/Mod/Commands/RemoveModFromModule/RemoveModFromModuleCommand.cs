using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RemoveModFromModule;

public sealed record RemoveModFromModuleCommand(
    ModProviderType Provider, ModProviderModId ProviderModId, ModuleId ModuleId) : IAppCommand;