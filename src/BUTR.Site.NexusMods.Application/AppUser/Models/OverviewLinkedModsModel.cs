using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record OverviewLinkedModsModel
{
    public required ModProviderModId ModId { get; init; }
    public required string? Name { get; init; }
    public required Guid[] OwnerUserIds { get; init; }
    public required Guid[] AllowedUserIds { get; init; }
    public required Guid[] ManuallyLinkedUserIds { get; init; }
    public required string[] ManuallyLinkedModuleIds { get; init; }
    public required string[] KnownModuleIds { get; init; }
}