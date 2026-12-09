using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.NexusMods.Services;

public interface INexusModsApiKeyRevalidator
{
    Task CheckAfterFailureAsync(AppUserId userId, NexusModsApiKey apiKey, CancellationToken ct);
}

[ScopedService<INexusModsApiKeyRevalidator>]
internal sealed class NexusModsApiKeyRevalidator(
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiClient nexusModsApiClient) : INexusModsApiKeyRevalidator
{
    public async Task CheckAfterFailureAsync(AppUserId userId, NexusModsApiKey apiKey, CancellationToken ct)
    {
        if (apiKey == NexusModsApiKey.None)
            return;

        var check = await nexusModsApiClient.ValidateAPIKeyAsync(apiKey, ct);
        await integrationService.RecordAsync(userId, check.Status, ct);
    }
}