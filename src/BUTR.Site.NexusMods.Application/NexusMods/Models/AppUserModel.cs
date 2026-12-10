using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record AppUserModel
{
    public required AppUserId AppUserId { get; init; }
    public required string Name { get; init; }
}