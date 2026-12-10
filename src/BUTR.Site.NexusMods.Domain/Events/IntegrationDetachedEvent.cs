using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>
/// Raised when an integration is detached into its own account, post-commit; targets the original owner.
/// </summary>
public record IntegrationDetachedEvent(AppUserId UserId, IntegrationType IntegrationType) : IAppEvent;