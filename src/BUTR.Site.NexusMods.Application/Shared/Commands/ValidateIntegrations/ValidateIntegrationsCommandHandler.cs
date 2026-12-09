using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Shared.Commands.ValidateIntegrations;

internal sealed class ValidateIntegrationsCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationHealthService integrationHealthService,
    ILogger<ValidateIntegrationsCommandHandler> logger,
    TimeProvider timeProvider) : IAppCommandHandler<ValidateIntegrationsCommand, int>
{
    private static readonly Duration RevalidateAfter = Duration.FromHours(23);

    public async ValueTask<Result<int>> Handle(ValidateIntegrationsCommand command, CancellationToken ct)
    {
        var cutoff = timeProvider.GetCurrentInstant() - RevalidateAfter;

        var checkableTypes = integrationHealthService.CheckableTypes;

        List<IntegrationEntity> due;
        await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead())
        {
            due = await unitOfRead.Query<IntegrationEntity>()
                .Where(x => checkableTypes.Contains(x.IntegrationType) && (x.LastValidatedAt == null || x.LastValidatedAt < cutoff))
                .ToListAsync(ct);
        }

        var validated = 0;
        var failed = 0;
        foreach (var integration in due)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await integrationHealthService.ValidateAndRecordAsync(integration, ct);
                validated++;
            }
            catch (Exception e)
            {
                failed++;
                logger.LogError(e, "Failed to validate {IntegrationType} integration for user {UserId}", integration.IntegrationType, integration.UserId);
            }
        }

        if (failed > 0)
            logger.LogWarning("Integration health sweep completed with {Failed} failure(s) out of {Total} due", failed, due.Count);

        return validated;
    }
}