using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.SetUserRole;

[ScopedService<IValidator<SetUserRoleCommand>>]
internal sealed class SetUserRoleCommandValidator : AbstractValidator<SetUserRoleCommand>
{
    public SetUserRoleCommandValidator()
    {
        RuleFor(x => x.Role)
            .Must(x => x == ApplicationRole.Moderator || x == ApplicationRole.Administrator)
            .WithMessage("Role must be 'moderator' or 'administrator'.");
    }
}