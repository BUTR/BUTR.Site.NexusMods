using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RemoveListingFromMod;

[ScopedService<IValidator<RemoveListingFromModCommand>>]
internal sealed class RemoveListingFromModCommandValidator : AbstractValidator<RemoveListingFromModCommand>
{
    public RemoveListingFromModCommandValidator()
    {
        RuleFor(x => x.Provider).IsListingProvider();
        RuleFor(x => x.ProviderModId).IsProviderModId();
    }
}
