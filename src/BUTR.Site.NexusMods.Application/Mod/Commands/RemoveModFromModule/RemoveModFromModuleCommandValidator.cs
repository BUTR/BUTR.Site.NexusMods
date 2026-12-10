using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RemoveModFromModule;

[ScopedService<IValidator<RemoveModFromModuleCommand>>]
internal sealed class RemoveModFromModuleCommandValidator : AbstractValidator<RemoveModFromModuleCommand>
{
    public RemoveModFromModuleCommandValidator()
    {
        RuleFor(x => x.Provider).IsListingProvider();
        RuleFor(x => x.ProviderModId).IsProviderModId();
        RuleFor(x => x.ModuleId).IsModuleId();
    }
}
