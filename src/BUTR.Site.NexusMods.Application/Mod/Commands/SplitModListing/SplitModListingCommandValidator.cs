using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.SplitModListing;

[ScopedService<IValidator<SplitModListingCommand>>]
internal sealed class SplitModListingCommandValidator : AbstractValidator<SplitModListingCommand>
{
    public SplitModListingCommandValidator()
    {
        RuleFor(x => x.Provider).IsListingProvider();
        RuleFor(x => x.ProviderModId).IsProviderModId();
    }
}
