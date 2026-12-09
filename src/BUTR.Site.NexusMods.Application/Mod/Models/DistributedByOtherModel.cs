using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record DistributedByOtherModel
{
    public required ModProviderType Provider { get; init; }
    public required ModProviderModId ProviderModId { get; init; }
    public required string? Name { get; init; }
    public required string[] ModuleIds { get; init; }
}