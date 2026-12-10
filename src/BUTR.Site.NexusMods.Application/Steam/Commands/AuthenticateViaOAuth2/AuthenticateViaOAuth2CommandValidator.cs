using BUTR.Site.NexusMods.Application.Validation;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.AuthenticateViaOAuth2;

[ScopedService<IValidator<AuthenticateViaOAuth2Command>>]
internal sealed class AuthenticateViaOAuth2CommandValidator : AbstractValidator<AuthenticateViaOAuth2Command>
{
    public AuthenticateViaOAuth2CommandValidator()
    {
        RuleFor(x => x.Queries).IsValidSteamOpenId();
    }
}