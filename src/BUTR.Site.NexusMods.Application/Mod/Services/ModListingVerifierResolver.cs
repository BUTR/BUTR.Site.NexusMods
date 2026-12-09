using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Mod.Services;

[ScopedService<IModListingVerifierResolver>]
public sealed class ModListingVerifierResolver(IServiceProvider serviceProvider) : IModListingVerifierResolver
{
    public IModListingVerifier? Get(ModProviderType providerType) =>
        serviceProvider.GetKeyedService<IModListingVerifier>(providerType);
}