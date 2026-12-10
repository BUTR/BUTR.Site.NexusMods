using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.AuthenticateViaOAuth2;

[ScopedService<IValidator<AuthenticateViaOAuth2Command>>]
internal sealed class AuthenticateViaOAuth2CommandValidator : AbstractValidator<AuthenticateViaOAuth2Command>
{
    public AuthenticateViaOAuth2CommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Missing authorization code.");

        RuleFor(x => x.State)
            .NotEmpty().WithMessage("Missing OAuth state.");
    }
}