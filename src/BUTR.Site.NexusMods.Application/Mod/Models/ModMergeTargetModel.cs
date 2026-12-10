using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record ModMergeTargetModel
{
    public required string Key { get; init; }
    public required ModId ModId { get; init; }
    public required string Name { get; init; }

    public required string[] Providers { get; init; }
}