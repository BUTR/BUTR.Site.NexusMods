using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.RegisterViaOAuth2;

/// <param name="RegistrationTicket">From a sign-in that found no account; stands in for the already spent assertion.</param>
public sealed record RegisterViaOAuth2Command(
    Dictionary<string, string> Queries,
    string? Email = null,
    string? RegistrationTicket = null) : IAppCommand<TokenResponse>;