using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Entities;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

internal abstract class TokenRefreshHealthValidatorBase<TConfig>(
    IIntegrationService integrationService) : IIntegrationHealthValidator
    where TConfig : class
{
    protected abstract JsonTypeInfo<TConfig> ConfigTypeInfo { get; }

    protected abstract Task<CredentialStatus?> ProbeAsync(TConfig configuration, CancellationToken ct);

    protected abstract Task<(TConfig? Configuration, CredentialStatus FailureStatus)> RefreshAsync(TConfig configuration, CancellationToken ct);

    public async Task<CredentialStatus> ValidateAsync(IntegrationEntity integration, CancellationToken ct)
    {
        var configuration = integrationService.DecryptConfiguration(integration, ConfigTypeInfo);
        if (configuration is null)
            return CredentialStatus.Transient;

        if (await ProbeAsync(configuration, ct) is { } probeStatus)
            return probeStatus;

        var (newConfiguration, failureStatus) = await RefreshAsync(configuration, ct);
        if (newConfiguration is null)
            return failureStatus;

        await integrationService.UpdateConfigurationAsync(integration.UserId, newConfiguration, ConfigTypeInfo, ct);
        return CredentialStatus.Valid;
    }
}