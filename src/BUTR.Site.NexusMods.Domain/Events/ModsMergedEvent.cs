using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

public record ModsMergedEvent(TenantId TenantId, ModId Source, ModId Target) : IAppEvent;