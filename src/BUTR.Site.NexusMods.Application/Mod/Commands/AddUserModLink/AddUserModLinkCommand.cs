using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddUserModLink;

public sealed record AddUserModLinkCommand(
    IntegrationType UserIntegrationType, string UserId, ModProviderType Provider, ModProviderModId ProviderModId) : IAppCommand, IHasUserRef;