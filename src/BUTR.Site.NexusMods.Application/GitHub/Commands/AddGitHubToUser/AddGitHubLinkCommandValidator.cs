using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.AddGitHubToUser;

[ScopedService<IValidator<AddGitHubLinkCommand>>]
internal sealed class AddGitHubLinkCommandValidator : AbstractValidator<AddGitHubLinkCommand>
{
    public AddGitHubLinkCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty();
    }
}