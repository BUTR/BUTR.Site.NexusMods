using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Raised when a staff role is explicitly granted, not when a merge copies existing grants over.</summary>
public record RoleGrantedEvent(AppUserId UserId, ApplicationRole Role) : IAppEvent;