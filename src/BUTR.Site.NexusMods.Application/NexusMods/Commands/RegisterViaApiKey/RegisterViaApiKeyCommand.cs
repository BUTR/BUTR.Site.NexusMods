using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.RegisterViaApiKey;

public sealed record RegisterViaApiKeyCommand(
    NexusModsApiKey ApiKey,
    string? Email = null) : IAppCommand<TokenResponse>;