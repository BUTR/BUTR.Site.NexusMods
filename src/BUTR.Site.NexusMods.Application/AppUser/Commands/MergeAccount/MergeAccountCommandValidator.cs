using BUTR.Site.NexusMods.Application.Validation;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.MergeAccount;

[ScopedService<IValidator<MergeAccountCommand>>]
internal sealed class MergeAccountCommandValidator : AbstractValidator<MergeAccountCommand>
{
    public MergeAccountCommandValidator()
    {
        RuleFor(x => x.Ticket).NotEmpty();
    }
}