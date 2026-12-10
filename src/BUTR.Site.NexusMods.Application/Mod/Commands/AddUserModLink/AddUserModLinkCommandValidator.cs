using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddUserModLink;

[ScopedService<IValidator<AddUserModLinkCommand>>]
internal sealed class AddUserModLinkCommandValidator : HasUserRefCommandValidator<AddUserModLinkCommand>
{
    public AddUserModLinkCommandValidator()
    {
        RuleFor(x => x.UserIntegrationType).IsDefinedEnum();
        RuleFor(x => x.Provider).IsListingProvider();
        RuleFor(x => x.ProviderModId).IsProviderModId();
    }
}
