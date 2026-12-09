using BUTR.Site.NexusMods.Application.Validation;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.CreateApiKey;

[ScopedService<IValidator<CreateApiKeyCommand>>]
internal sealed class CreateApiKeyCommandValidator : AbstractValidator<CreateApiKeyCommand>
{
    public CreateApiKeyCommandValidator()
    {
        RuleFor(x => x.Name).IsValidName();
    }
}