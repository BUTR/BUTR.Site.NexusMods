using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.AuthenticateViaApiKey;

public sealed record AuthenticateViaApiKeyCommand(
    NexusModsApiKey ApiKey) : IAppCommand<TokenResponse>;