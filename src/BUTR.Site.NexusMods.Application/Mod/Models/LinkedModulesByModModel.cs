using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record LinkedModulesByModModel
{
    public required ModProviderModId ModId { get; init; }
    public required string Name { get; init; }
    public required LinkedModuleModel[] Modules { get; init; }
    public required string FirstModuleId { get; init; }
    public required Instant LastLinkedAt { get; init; }
}