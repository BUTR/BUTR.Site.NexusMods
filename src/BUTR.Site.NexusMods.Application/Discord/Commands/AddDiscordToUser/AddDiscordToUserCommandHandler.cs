using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Commands;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.Discord.Commands.AddDiscordToUser;

internal sealed class AddDiscordToUserCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    [FromKeyedServices(IntegrationType.Discord)] IIntegrationService integrationService,
    IAccountMergeService accountMergeService,
    IDiscordClient discordClient)
    : OAuthLinkCommandHandlerBase<AddDiscordToUserCommand, DiscordConfiguration>(userService, integrationService, accountMergeService)
{
    protected override JsonTypeInfo<DiscordConfiguration> ConfigTypeInfo => SerializerContext.Default.DiscordConfiguration;

    protected override async Task<(IntegrationUserId Id, DiscordConfiguration Config)?> ExchangeAndBuildAsync(AddDiscordToUserCommand command, CancellationToken ct)
    {
        var tokens = await discordClient.CreateTokensAsync(command.Code, ct);
        if (tokens is null)
            return null;

        var userInfo = await discordClient.GetUserInfoAsync(tokens.AccessToken, ct);
        if (userInfo is null)
            return null;

        var discordId = IntegrationUserId.From(userInfo.Id);
        return (discordId, new DiscordConfiguration
        {
            UserId = discordId,
            Name = userInfo.Username,
            AccessToken = tokens.AccessToken,
            RefreshToken = tokens.RefreshToken,
            ExpiresAt = tokens.ExpiresAt,
        });
    }

    protected override async ValueTask<Result?> OnLinkedAsync(AppUserId userId, DiscordConfiguration config, CancellationToken ct)
    {
        var role = userService.HighestRole();

        var linkedModsCount = await GetLinkedModCountAsync(userId, ct);

        var result = await discordClient.PushMetadataAsync(config.AccessToken, new DiscordMetadata(
            1,
            role == ApplicationRole.Moderator ? 1 : 0,
            role.Precedence >= ApplicationRole.Administrator.Precedence ? 1 : 0,
            linkedModsCount), ct);

        if (!result)
            return new FailureException("Failed to link!");

        return null;
    }

    private async Task<int> GetLinkedModCountAsync(AppUserId userId, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);

        return await UserModAccess.LinkedModIds(unitOfRead, userId).CountAsync(ct);
    }
}