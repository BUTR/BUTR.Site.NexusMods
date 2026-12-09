using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.AuthenticateViaOAuth2;

public sealed record AuthenticateViaOAuth2Command(
    Dictionary<string, string> Queries) : IAppCommand<TokenResponse>;