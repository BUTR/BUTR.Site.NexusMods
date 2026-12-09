using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.MergeMods;

[ScopedService<IValidator<MergeModsCommand>>]
internal sealed class MergeModsCommandValidator : AbstractValidator<MergeModsCommand>
{
    public MergeModsCommandValidator()
    {
        RuleFor(x => x)
            .Must(x => x.ModId != x.TargetModId).WithMessage("Cannot merge a mod into itself.");
    }
}