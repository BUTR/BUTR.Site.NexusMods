using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.RegisterViaApiKey;

[ScopedService<IValidator<RegisterViaApiKeyCommand>>]
internal sealed class RegisterViaApiKeyCommandValidator : AbstractValidator<RegisterViaApiKeyCommand>
{
    public RegisterViaApiKeyCommandValidator()
    {
        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("A valid email address is required.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}