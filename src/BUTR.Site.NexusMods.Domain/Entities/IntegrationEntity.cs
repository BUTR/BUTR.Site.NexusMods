using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class IntegrationEntity : EntityWithEvents
{
    /// <summary>
    /// Raises <see cref="IntegrationLinkedEvent"/>; a re-link of an existing row raises it through <see cref="Relink"/>.
    /// </summary>
    public static IntegrationEntity Create(IntegrationType integrationType, IntegrationUserId integrationUserId, AppUserId userId, byte[] configurationEnc, Instant now)
    {
        var entity = new IntegrationEntity
        {
            IntegrationType = integrationType,
            IntegrationUserId = integrationUserId,
            UserId = userId,
            ConfigurationEnc = configurationEnc,
            CreatedAt = now,
            LastUsedAt = now,
            LastRefreshedAt = now,
        };
        entity.AddDomainEvent(new IntegrationLinkedEvent(userId, integrationType));
        return entity;
    }

    [IsIdentity]
    public required IntegrationType IntegrationType { get; init; }
    [IsIdentity]
    public required IntegrationUserId IntegrationUserId { get; init; }

    public required AppUserId UserId { get; set; }

    public required byte[] ConfigurationEnc { get; set; }

    public required Instant CreatedAt { get; init; }
    public required Instant LastRefreshedAt { get; set; }
    public required Instant LastUsedAt { get; set; }

    public Instant? LastValidatedAt { get; private set; }
    public Instant? InvalidatedAt { get; private set; }

    public Instant? ReauthNotifiedAt { get; private set; }

    public bool IsHealthy => InvalidatedAt is null;

    public bool NeedsReauthNotification => InvalidatedAt is not null && ReauthNotifiedAt is null;

    public void MarkValidated(Instant now)
    {
        LastValidatedAt = now;
        InvalidatedAt = null;
        ReauthNotifiedAt = null;
    }

    public bool MarkInvalidated(Instant now)
    {
        LastValidatedAt = now;
        var transitioned = InvalidatedAt is null;
        if (transitioned)
            InvalidatedAt = now;
        // Re-raised on every failing sweep until the alert is queued and ReauthNotifiedAt is stamped.
        if (NeedsReauthNotification)
            AddDomainEvent(new IntegrationNeedsReauthEvent(UserId, IntegrationType));
        return transitioned;
    }

    public void MarkReauthNotified(Instant now) => ReauthNotifiedAt = now;

    /// <summary>Replaces the credentials of the owner's existing row; the blob must be protected for <see cref="UserId"/>.</summary>
    public void Relink(byte[] configurationEnc, Instant now)
    {
        ConfigurationEnc = configurationEnc;
        LastUsedAt = now;
        LastRefreshedAt = now;
        MarkValidated(now);
        AddDomainEvent(new IntegrationLinkedEvent(UserId, IntegrationType));
    }

    public void MarkDetached() => AddDomainEvent(new IntegrationDetachedEvent(UserId, IntegrationType));

    public void MarkRemoved() => AddDomainEvent(new IntegrationRemovedEvent(UserId, IntegrationType));

    public AppUserEntity User { get; init; } = null!;

    private readonly List<AppUserToOwnedTenantEntity> _ownedTenants = [];
    public IReadOnlyCollection<AppUserToOwnedTenantEntity> OwnedTenants => _ownedTenants;

    private readonly List<IntegrationLinkedListingEntity> _linkedListings = [];
    public IReadOnlyCollection<IntegrationLinkedListingEntity> LinkedListings => _linkedListings;
}