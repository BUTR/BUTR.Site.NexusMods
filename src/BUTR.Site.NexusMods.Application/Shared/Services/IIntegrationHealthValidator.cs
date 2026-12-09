using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Entities;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

public interface IIntegrationHealthValidator
{
    Task<CredentialStatus> ValidateAsync(IntegrationEntity integration, CancellationToken ct);
}