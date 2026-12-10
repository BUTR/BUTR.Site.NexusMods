using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

internal static class IntegrationServiceExtensions
{
    public static string RelinkRequiredMessage(IntegrationType type) =>
        $"The stored {type.DisplayName()} connection can no longer be read. Sign in with {type.DisplayName()} again, or unlink and link it again.";

    public static async Task<AppUserId> ResolveAppUserIdOrThrowAsync(this IIntegrationServiceResolver resolver, IQueryContext context, IHasUserRef userRef, CancellationToken ct)
    {
        var userId = await resolver.ResolveAppUserIdAsync(context, userRef, ct);
        if (userId == AppUserId.None)
            throw new NotFoundException("User not found!");

        return userId;
    }

    public static async Task<IntegrationEntity> GetIntegrationOrThrowAsync(
        this IIntegrationService integrationService, IntegrationUserId userId, CancellationToken ct)
        => await integrationService.GetIntegration(userId, ct)
            ?? throw new NotFoundException("No account found for this identity. Please register.");

    public static async Task<(IntegrationEntity Integration, TConfiguration Configuration)> GetDataOrThrowAsync<TConfiguration>(
        this IIntegrationService integrationService, IntegrationUserId userId, JsonTypeInfo<TConfiguration> jsonTypeInfo, CancellationToken ct)
        where TConfiguration : class
    {
        var (integration, configuration) = await integrationService.GetData(userId, jsonTypeInfo, ct);
        if (integration is null)
            throw new NotFoundException("No account found for this identity. Please register.");
        if (configuration is null)
            throw new FailureException(RelinkRequiredMessage(integration.IntegrationType));

        return (integration, configuration);
    }
}