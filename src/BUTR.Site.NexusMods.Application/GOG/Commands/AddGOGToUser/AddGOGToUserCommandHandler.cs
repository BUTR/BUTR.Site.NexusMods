using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.GOG.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Commands;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.DependencyInjection;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.GOG.Commands.AddGOGToUser;

internal sealed class AddGOGToUserCommandHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.GOG)] IIntegrationService integrationService,
    IAccountMergeService accountMergeService,
    IGOGAuthClient gogAuthClient,
    IGOGEmbedClient gogEmbedClient)
    : OAuthLinkCommandHandlerBase<AddGOGToUserCommand, GOGConfiguration>(userService, integrationService, accountMergeService)
{
    protected override JsonTypeInfo<GOGConfiguration> ConfigTypeInfo => SerializerContext.Default.GOGConfiguration;

    protected override async Task<(IntegrationUserId Id, GOGConfiguration Config)?> ExchangeAndBuildAsync(AddGOGToUserCommand command, CancellationToken ct)
    {
        var tokens = await gogAuthClient.CreateTokensAsync(command.Code, ct);
        if (tokens is null)
            return null;

        var userInfo = await gogEmbedClient.GetUserInfoAsync(tokens.AccessToken, ct);
        if (userInfo is null)
            return null;

        var gogUserId = IntegrationUserId.From(userInfo.Id);
        return (gogUserId, new GOGConfiguration
        {
            UserId = gogUserId,
            Name = userInfo.Username,
            AccessToken = tokens.AccessToken,
            RefreshToken = tokens.RefreshToken,
            ExpiresAt = tokens.ExpiresAt,
        });
    }
}