using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

public interface IIntegrationHealthService
{
    IReadOnlyCollection<IntegrationType> CheckableTypes { get; }

    Task<CredentialStatus> ValidateAndRecordAsync(IntegrationEntity integration, CancellationToken ct);
}

[ScopedService<IIntegrationHealthService>]
internal sealed class IntegrationHealthService(IServiceProvider serviceProvider) : IIntegrationHealthService
{
    public IReadOnlyCollection<IntegrationType> CheckableTypes => field ??= Enum.GetValues<IntegrationType>()
        .Where(x => serviceProvider.GetKeyedService<IIntegrationHealthValidator>(x) is not null)
        .ToArray();

    public async Task<CredentialStatus> ValidateAndRecordAsync(IntegrationEntity integration, CancellationToken ct)
    {
        var validator = serviceProvider.GetKeyedService<IIntegrationHealthValidator>(integration.IntegrationType);
        if (validator is null)
            return CredentialStatus.Valid;

        var status = await validator.ValidateAsync(integration, ct);

        var integrationService = serviceProvider.GetRequiredKeyedService<IIntegrationService>(integration.IntegrationType);
        await integrationService.RecordAsync(integration.UserId, status, ct);

        return status;
    }
}