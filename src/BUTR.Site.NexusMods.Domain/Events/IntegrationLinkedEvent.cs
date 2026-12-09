using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Raised when an integration is (re)linked to a user, post-commit.</summary>
public record IntegrationLinkedEvent(AppUserId UserId, IntegrationType IntegrationType) : IAppEvent;