using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Discord.Commands.AddDiscordToUser;

[ScopedService<IValidator<AddDiscordToUserCommand>>]
internal sealed class AddDiscordToUserCommandValidator : AbstractValidator<AddDiscordToUserCommand>
{
    public AddDiscordToUserCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty();
    }
}