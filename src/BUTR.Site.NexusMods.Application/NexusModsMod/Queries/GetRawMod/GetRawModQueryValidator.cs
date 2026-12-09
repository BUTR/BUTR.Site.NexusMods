using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Queries.GetRawMod;

[ScopedService<IValidator<GetRawModQuery>>]
internal sealed class GetRawModQueryValidator : AbstractValidator<GetRawModQuery>
{
    public GetRawModQueryValidator()
    {
        RuleFor(x => x.NexusModsModId).Must(x => x.IsInitialized()).WithMessage("'nexus-mods-mod-id' is required.");
    }
}
