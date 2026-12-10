using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.RevokeApiKey;

public sealed record RevokeApiKeyCommand(ApiKeyId ApiKeyId) : IAppCommand;