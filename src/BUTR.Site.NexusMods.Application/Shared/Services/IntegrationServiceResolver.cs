using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

[ScopedService<IIntegrationServiceResolver>]
public sealed class IntegrationServiceResolver(IServiceProvider serviceProvider) : IIntegrationServiceResolver
{
    public IIntegrationService Get(ModProviderType providerType)
    {
        var integrationType = providerType.ToIntegrationType();
        if (integrationType == IntegrationType.None)
            throw new InvalidInputException($"Mod provider '{providerType}' has no integration.");

        return serviceProvider.GetRequiredKeyedService<IIntegrationService>(integrationType);
    }

    public IIntegrationService Get(IntegrationType integrationType) => integrationType switch
    {
        IntegrationType.None => throw new InvalidInputException("'None' is not an integration."),
        _ => serviceProvider.GetRequiredKeyedService<IIntegrationService>(integrationType),
    };

    public async Task<AppUserId> ResolveAppUserIdAsync(IQueryContext context, IHasUserRef userRef, CancellationToken ct) => userRef.ToUserRef() switch
    {
        UserRef.Site s => (await context.Query<AppUserEntity>().Where(e => e.Id == s.Id).FirstOrDefaultAsync(ct))?.Id ?? AppUserId.None,
        UserRef.Integration i => (await Get(i.Type).GetIntegration(i.UserId, ct))?.UserId ?? AppUserId.None,
        _ => AppUserId.None,
    };
}