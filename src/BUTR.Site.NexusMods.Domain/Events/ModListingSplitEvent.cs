using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

public record ModListingSplitEvent(TenantId TenantId, ModId SourceMod, ModId NewMod, ModProviderType Provider, ModProviderModId ProviderModId) : IAppEvent;