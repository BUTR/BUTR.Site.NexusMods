using BUTR.Site.NexusMods.Domain.Entities;

namespace BUTR.Site.NexusMods.Domain.Events;

public record ModProviderUserRenamedEvent(ModProviderUserEntity Entity, string? OldName) : IAppEvent;