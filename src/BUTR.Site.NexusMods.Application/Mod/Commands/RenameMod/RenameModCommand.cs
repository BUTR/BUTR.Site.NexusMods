using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RenameMod;

public sealed record RenameModCommand(ModId ModId, string Name) : IAppCommand;