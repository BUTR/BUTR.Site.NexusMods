using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record LinkedModModel
{
    public ModProviderModId ModId { get; init; }
    public Instant LinkedAt { get; init; }
}