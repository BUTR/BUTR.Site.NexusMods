using BUTR.Site.NexusMods.Application.AppUser.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

[ScopedService<IModProbe<NexusModsModId>>]
internal sealed class NexusModsModProbe(
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiKeyRevalidator apiKeyRevalidator,
    INexusModsApiClient nexusModsAPIClient,
    IUnitOfWorkFactory unitOfWorkFactory,
    ICurrentUserService userService) : IModProbe<NexusModsModId>
{
    public async Task<Result?> ProbeUpsertAndAuthorizeAsync(NexusModsModId modId, LinkModContext context, bool requireCallerOwnership, CancellationToken ct)
    {
        var gameDomain = context.Tenant.ToGameDomain();
        var nexusModsUserId = userService.NexusModsUserId!.Value;

        var (integration, configuration) = await integrationService.GetDataOrThrowAsync(nexusModsUserId, SerializerContext.Default.NexusModsConfiguration, ct);

        if (configuration.APIKey is not { } apiKey || apiKey == NexusModsApiKey.None)
            return new InvalidInputException("API key is required.");

        if (await nexusModsAPIClient.GetModAsync(gameDomain, modId, apiKey, ct) is not { } modInfo)
        {
            await apiKeyRevalidator.CheckAfterFailureAsync(integration.UserId, apiKey, ct);
            return new NotFoundException("Mod not found!");
        }

        await ModProviderInfo.UpsertNexusModsAsync(unitOfWorkFactory, context.Tenant, modInfo.Id, modInfo.Name, modInfo.User.Id, NexusModsUserName.From(modInfo.User.Name), ct);

        if (!context.Role.IsStaff() && (context.CallerUserId != context.TargetUserId || (requireCallerOwnership && modInfo.User.Id != nexusModsUserId)))
            return new AccessDeniedException("User does not have access to the mod!");

        return null;
    }
}