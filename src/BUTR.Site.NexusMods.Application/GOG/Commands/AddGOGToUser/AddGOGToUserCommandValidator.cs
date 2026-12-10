using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.GOG.Commands.AddGOGToUser;

[ScopedService<IValidator<AddGOGToUserCommand>>]
internal sealed class AddGOGToUserCommandValidator : AbstractValidator<AddGOGToUserCommand>
{
    public AddGOGToUserCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty();
    }
}