using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>
/// Raised while an invalidated integration has not yet had its re-auth alert queued; re-raised on every
/// failing sweep until the handler queues the alert and stamps <c>ReauthNotifiedAt</c> in the same transaction.
/// </summary>
public record IntegrationNeedsReauthEvent(AppUserId UserId, IntegrationType IntegrationType) : IAppEvent;