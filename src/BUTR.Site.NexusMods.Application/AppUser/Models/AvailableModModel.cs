using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record AvailableModModel
{
    public required ModProviderModId ModId { get; init; }
    public required string? Name { get; init; }
}