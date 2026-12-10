using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.LinkListingToUser;

[ScopedService<IValidator<LinkListingToUserCommand>>]
internal sealed class LinkListingToUserCommandValidator : AbstractValidator<LinkListingToUserCommand>
{
    public LinkListingToUserCommandValidator()
    {
        RuleFor(x => x.Provider).IsListingProvider();
        RuleFor(x => x.ProviderModId).IsProviderModId();
    }
}
