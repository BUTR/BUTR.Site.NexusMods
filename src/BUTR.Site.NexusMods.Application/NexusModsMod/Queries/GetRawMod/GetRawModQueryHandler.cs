using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Services;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Queries.GetRawMod;

internal sealed class GetRawModQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiKeyRevalidator apiKeyRevalidator,
    INexusModsApiClient nexusModsApiClient) : IAppQueryHandler<GetRawModQuery, RawNexusModsModModel>
{
    public async ValueTask<Result<RawNexusModsModModel?>> Handle(GetRawModQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var gameDomain = tenant.ToGameDomain();

        var nexusModsUserId = userService.NexusModsUserId;
        if (nexusModsUserId is null)
            return new AccessDeniedException("User does not have a linked Nexus Mods account!");

        var (integration, configuration) = await integrationService.GetDataOrThrowAsync(nexusModsUserId.Value, SerializerContext.Default.NexusModsConfiguration, ct);

        if (configuration.APIKey is not { } apiKey || apiKey == NexusModsApiKey.None)
            return new InvalidInputException("API key is required.");

        if (await nexusModsApiClient.GetModAsync(gameDomain, query.NexusModsModId, apiKey, ct) is not { } modInfo)
        {
            await apiKeyRevalidator.CheckAfterFailureAsync(integration.UserId, apiKey, ct);
            return new NotFoundException("Mod not found!");
        }

        if (configuration.UserId != modInfo.User.Id)
            return new AccessDeniedException("User does not have access to the mod!");

        return new RawNexusModsModModel(modInfo.Id, modInfo.Name);
    }
}