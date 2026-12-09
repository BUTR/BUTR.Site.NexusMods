using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Discord.Commands.UpdateDiscordMetadata;

internal sealed class UpdateDiscordMetadataCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    [FromKeyedServices(IntegrationType.Discord)] IIntegrationService integrationService,
    IIntegrationHealthService integrationHealthService,
    IDiscordClient discordClient) : IAppCommandHandler<UpdateDiscordMetadataCommand>
{
    public async ValueTask<Result> Handle(UpdateDiscordMetadataCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;
        var role = userService.HighestRole();

        var discordUserId = userService.DiscordUserId;
        if (discordUserId is null)
            return new AccessDeniedException("User does not have a linked Nexus Mods account!");

        var (integration, configuration) = await integrationService.GetDataOrThrowAsync(IntegrationUserId.From(discordUserId), SerializerContext.Default.DiscordConfiguration, ct);

        var userInfo = await discordClient.GetUserInfoAsync(configuration.AccessToken, ct);
        if (userInfo is null)
        {
            await integrationHealthService.ValidateAndRecordAsync(integration, ct);
            return new FailureException("Failed to link!");
        }

        var linkedModsCount = await GetLinkedNexusModsModCountAsync(userId, ct);

        var result = await discordClient.PushMetadataAsync(configuration.AccessToken, new DiscordMetadata(
            1,
            role == ApplicationRole.Moderator ? 1 : 0,
            role.Precedence >= ApplicationRole.Administrator.Precedence ? 1 : 0,
            linkedModsCount), ct);

        if (!result)
            return new FailureException("Failed to link!");

        return Result.Success();
    }

    private async Task<int> GetLinkedNexusModsModCountAsync(AppUserId userId, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);

        return await UserModAccess.LinkedModIds(unitOfRead, userId).CountAsync(ct);
    }
}