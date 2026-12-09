using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Helpers;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.UpdateUserProfile;

[ScopedService<IValidator<UpdateUserProfileCommand>>]
internal sealed class UpdateUserProfileCommandValidator : AbstractValidator<UpdateUserProfileCommand>
{
    public UpdateUserProfileCommandValidator()
    {
        RuleFor(x => x.Username)
            .Custom((username, context) =>
            {
                if (UsernameRules.GetError(username) is { } error)
                    context.AddFailure(error);
            })
            .When(x => !string.IsNullOrWhiteSpace(x.Username)); // blank means "unchanged"

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("A valid email address is required.")
            .MaximumLength(254).WithMessage("Email cannot be longer than 254 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}
