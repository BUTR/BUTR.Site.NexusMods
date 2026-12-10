using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

public record ModRenamedEvent(ModEntity Entity, ModName OldName) : IAppEvent;