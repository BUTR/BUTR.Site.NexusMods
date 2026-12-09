using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RemoveUserModLink;

[ScopedService<IValidator<RemoveUserModLinkCommand>>]
internal sealed class RemoveUserModLinkCommandValidator : AbstractValidator<RemoveUserModLinkCommand>
{
    public RemoveUserModLinkCommandValidator()
    {
        RuleFor(x => x.LinkType).IsDefinedEnum();
        RuleFor(x => x.UserIntegrationType).IsDefinedEnum();
    }
}
