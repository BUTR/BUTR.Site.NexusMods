using BUTR.Site.NexusMods.Application.Validation;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.AddSteamToUser;

[ScopedService<IValidator<AddSteamToUserCommand>>]
internal sealed class AddSteamToUserCommandValidator : AbstractValidator<AddSteamToUserCommand>
{
    public AddSteamToUserCommandValidator()
    {
        RuleFor(x => x.Queries).IsValidSteamOpenId();
    }
}