using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddModToModule;

[ScopedService<IValidator<AddModToModuleCommand>>]
internal sealed class AddModToModuleCommandValidator : AbstractValidator<AddModToModuleCommand>
{
    public AddModToModuleCommandValidator()
    {
        RuleFor(x => x.Provider).IsListingProvider();
        RuleFor(x => x.ProviderModId).IsProviderModId();
        RuleFor(x => x.ModuleId).IsModuleId();
    }
}
