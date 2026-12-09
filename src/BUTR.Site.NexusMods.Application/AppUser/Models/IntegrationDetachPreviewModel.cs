using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record IntegrationDetachPreviewModel
{
    public required ModProviderType Provider { get; init; }
    public required string ProviderModId { get; init; }
    public required string ListingName { get; init; }
    public required Guid ModId { get; init; }
    public required string ModName { get; init; }
}