using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.MergeMods;

public sealed record MergeModsCommand(ModId ModId, ModId TargetModId) : IAppCommand;