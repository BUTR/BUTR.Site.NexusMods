using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModReleases;

[ScopedService<IValidator<GetModReleasesQuery>>]
internal sealed class GetModReleasesQueryValidator : AbstractValidator<GetModReleasesQuery>
{
    public GetModReleasesQueryValidator()
    {
        RuleFor(x => x.ModId).Must(x => x.IsInitialized()).WithMessage("'mod-id' is required.");
        RuleFor(x => x.ModProviderType).IsListingProvider();
    }
}
