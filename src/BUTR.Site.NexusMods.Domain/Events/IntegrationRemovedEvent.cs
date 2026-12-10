using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Raised when an integration is disconnected (removed outright) from a user, post-commit.</summary>
public record IntegrationRemovedEvent(AppUserId UserId, IntegrationType IntegrationType) : IAppEvent;