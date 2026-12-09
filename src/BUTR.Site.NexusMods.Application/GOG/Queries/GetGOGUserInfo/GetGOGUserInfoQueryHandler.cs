using BUTR.Site.NexusMods.Application.GOG.HttpClients;
using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.GOG.Queries.GetGOGUserInfo;

internal sealed class GetGOGUserInfoQueryHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.GOG)] IIntegrationService integrationService,
    IIntegrationHealthService integrationHealthService,
    IGOGEmbedClient gogEmbedClient)
    : IntegrationUserInfoQueryHandlerBase<GetGOGUserInfoQuery, GOGUserInfoModel, GOGConfiguration>(userService, integrationService, integrationHealthService)
{
    protected override string ProviderName => "GOG";
    protected override string? GetLinkedUserId(ICurrentUserService s) => s.GOGUserId;
    protected override JsonTypeInfo<GOGConfiguration> ConfigTypeInfo => SerializerContext.Default.GOGConfiguration;
    protected override Task<GOGUserInfoModel?> FetchUserInfoAsync(GOGConfiguration configuration, CancellationToken ct) =>
        gogEmbedClient.GetUserInfoAsync(configuration.AccessToken, ct);
}