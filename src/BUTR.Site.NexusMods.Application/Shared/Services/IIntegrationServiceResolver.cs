using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

public interface IIntegrationServiceResolver
{
    IIntegrationService Get(ModProviderType providerType);
    IIntegrationService Get(IntegrationType integrationType);

    Task<AppUserId> ResolveAppUserIdAsync(IQueryContext context, IHasUserRef userRef, CancellationToken ct);
}