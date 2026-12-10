using BUTR.Site.NexusMods.Application.Validation;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.RegisterViaOAuth2;

[ScopedService<IValidator<RegisterViaOAuth2Command>>]
internal sealed class RegisterViaOAuth2CommandValidator : AbstractValidator<RegisterViaOAuth2Command>
{
    public RegisterViaOAuth2CommandValidator()
    {
        RuleFor(x => x.Queries).IsValidSteamOpenId();

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("A valid email address is required.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}