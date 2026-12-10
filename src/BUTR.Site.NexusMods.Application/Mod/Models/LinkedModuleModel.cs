using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record LinkedModuleModel
{
    public required ModuleId ModuleId { get; init; }
    public required Instant LinkedAt { get; init; }
}