using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Discord.Commands.RemoveDiscordFromUser;

internal sealed class RemoveDiscordFromUserCommandHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.Discord)] IIntegrationService integrationService,
    IDiscordClient discordClient)
    : RemoveIntegrationCommandHandlerBase<RemoveDiscordFromUserCommand>(userService, integrationService)
{
    protected override async ValueTask<Result?> OnBeforeRemoveAsync(AppUserId userId, CancellationToken ct)
    {
        var discordUserId = UserService.DiscordUserId;
        if (discordUserId is null)
            return Result.Success();

        var (integration, configuration) = await IntegrationService.GetData(IntegrationUserId.From(discordUserId), SerializerContext.Default.DiscordConfiguration, ct);
        if (integration is null)
            return Result.Success();

        // Unreadable credentials cannot reset the Discord metadata, but must not block the unlink.
        if (configuration is null)
            return null;

        if (!await discordClient.PushMetadataAsync(configuration.AccessToken, new DiscordMetadata(0, 0, 0, 0), ct))
            return new FailureException("Failed to unlink!");

        return null;
    }
}