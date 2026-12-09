using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class IntegrationLinkedListingEntity : ITenantEntity
{
    public static IntegrationLinkedListingEntity Create(
        TenantId tenant,
        IntegrationType integrationType,
        IntegrationUserId integrationUserId,
        ModProviderType provider,
        ModProviderModId providerModId,
        AppUserToModLinkType linkType,
        AppUserId? createdBy = null,
        Instant? createdAt = null) => new()
        {
            TenantId = tenant,
            IntegrationType = integrationType,
            IntegrationUserId = integrationUserId,
            ModProviderType = provider,
            ProviderModId = providerModId,
            LinkType = linkType,
            CreatedBy = createdBy,
            CreatedAt = createdAt,
        };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required IntegrationType IntegrationType { get; init; }

    [IsIdentity]
    public required IntegrationUserId IntegrationUserId { get; init; }

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderModId ProviderModId { get; init; }

    public required AppUserToModLinkType LinkType { get; init; }

    public AppUserId? CreatedBy { get; init; }
    public Instant? CreatedAt { get; init; }

    public IntegrationEntity Integration { get; init; } = null!;
    public ModListingEntity Listing { get; init; } = null!;
}