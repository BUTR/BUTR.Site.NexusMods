using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.NexusMods.Queries.GetNexusModsUserInfo;

internal sealed class GetNexusModsUserInfoQueryHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    IIntegrationHealthService integrationHealthService,
    INexusModsApiClient nexusModsApiClient,
    INexusModsUserClient nexusModsUserClient) : IAppQueryHandler<GetNexusModsUserInfoQuery, NexusModsUserInfoModel?>
{
    public async ValueTask<Result<NexusModsUserInfoModel?>> Handle(GetNexusModsUserInfoQuery query, CancellationToken ct)
    {
        var nexusModsUserId = userService.NexusModsUserId;
        if (nexusModsUserId is null)
            return new AccessDeniedException("User does not have a linked Nexus Mods account!");

        var (integration, configuration) = await integrationService.GetDataOrThrowAsync(nexusModsUserId.Value, SerializerContext.Default.NexusModsConfiguration, ct);

        if (configuration.AuthenticationType == NexusModsAuthenticationType.OAuth2)
        {
            var result = configuration.AccessToken is null
                ? null
                : await nexusModsUserClient.GetUserInfoAsync(configuration.AccessToken, configuration.RefreshToken, ct);
            if (result is null)
            {
                await integrationHealthService.ValidateAndRecordAsync(integration, ct);
                return new FailureException("Failed to get user info!");
            }

            return new NexusModsUserInfoModel
            {
                UserId = result.UserId,
                Name = result.Name,
                EMail = result.EMail,
                AvatarUrl = result.AvatarUrl,
            };
        }

        if (configuration.AuthenticationType == NexusModsAuthenticationType.ApiKey)
        {
            if (configuration.APIKey is not { } apiKey || apiKey == NexusModsApiKey.None)
                return new FailureException("No API key is stored for this account!");

            var validation = await nexusModsApiClient.ValidateAPIKeyAsync(apiKey, ct);
            await integrationService.RecordAsync(integration.UserId, validation.Status, ct);
            if (validation.Value is not { } result)
                return new FailureException("Failed to get user info!");

            return new NexusModsUserInfoModel
            {
                UserId = result.UserId,
                Name = result.Name,
                EMail = result.EMail,
                AvatarUrl = result.ProfileUrl,
            };
        }

        return new FailureException("Unsupported Nexus Mods authentication type!");
    }
}