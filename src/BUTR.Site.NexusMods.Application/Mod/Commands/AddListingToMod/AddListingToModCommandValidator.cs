using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddListingToMod;

[ScopedService<IValidator<AddListingToModCommand>>]
internal sealed class AddListingToModCommandValidator : AbstractValidator<AddListingToModCommand>
{
    public AddListingToModCommandValidator()
    {
        RuleFor(x => x.Provider).IsListingProvider();
        RuleFor(x => x.ProviderModId).IsProviderModId();
    }
}
