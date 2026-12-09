using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.AuthenticateViaOAuth2;

public sealed record AuthenticateViaOAuth2Command(
    string Code, Guid State) : IAppCommand<TokenResponse>;