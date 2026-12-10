using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Discord.Queries.GetDiscordUserInfo;

internal sealed class GetDiscordUserInfoQueryHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.Discord)] IIntegrationService integrationService,
    IIntegrationHealthService integrationHealthService,
    IDiscordClient discordClient)
    : IntegrationUserInfoQueryHandlerBase<GetDiscordUserInfoQuery, DiscordUserInfoModel, DiscordConfiguration>(userService, integrationService, integrationHealthService)
{
    protected override string ProviderName => "Discord";
    protected override string? GetLinkedUserId(ICurrentUserService s) => s.DiscordUserId;
    protected override JsonTypeInfo<DiscordConfiguration> ConfigTypeInfo => SerializerContext.Default.DiscordConfiguration;
    protected override Task<DiscordUserInfoModel?> FetchUserInfoAsync(DiscordConfiguration configuration, CancellationToken ct) =>
        discordClient.GetUserInfoAsync(configuration.AccessToken, ct);
}