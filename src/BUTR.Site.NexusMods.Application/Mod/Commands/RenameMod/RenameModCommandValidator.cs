using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RenameMod;

[ScopedService<IValidator<RenameModCommand>>]
internal sealed class RenameModCommandValidator : AbstractValidator<RenameModCommand>
{
    public RenameModCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name cannot be empty.")
            .Must(x => (x ?? string.Empty).Trim().Length <= ModName.MaxLength)
            .WithMessage($"Name cannot be longer than {ModName.MaxLength} characters.");
    }
}