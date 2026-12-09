using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.SendTestEmail;

[ScopedService<IValidator<SendTestEmailCommand>>]
internal sealed class SendTestEmailCommandValidator : AbstractValidator<SendTestEmailCommand>
{
    public SendTestEmailCommandValidator()
    {
        RuleFor(x => x.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("An email address is required.")
            .EmailAddress().WithMessage("A valid email address is required.");
    }
}