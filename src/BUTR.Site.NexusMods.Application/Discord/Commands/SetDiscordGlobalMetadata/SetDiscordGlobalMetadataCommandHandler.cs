using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Shared.Helpers;

namespace BUTR.Site.NexusMods.Application.Discord.Commands.SetDiscordGlobalMetadata;

internal sealed class SetDiscordGlobalMetadataCommandHandler(
    IDiscordClient discordClient) : IAppCommandHandler<SetDiscordGlobalMetadataCommand>
{
    public async ValueTask<Result> Handle(SetDiscordGlobalMetadataCommand command, CancellationToken ct)
    {
        var result = await discordClient.SetGlobalMetadataAsync([
            new(DiscordConstants.BUTRModAuthor, "BUTR Mod Author", "Linked with the BUTR Site", DiscordGlobalMetadataType.BOOLEAN_EQUAL),
            new(DiscordConstants.BUTRModerator, "BUTR Moderator", "Moderator of BUTR Site", DiscordGlobalMetadataType.BOOLEAN_EQUAL),
            new(DiscordConstants.BUTRAdministrator, "BUTR Administrator", "Administrator of BUTR Site", DiscordGlobalMetadataType.BOOLEAN_EQUAL),
            new(DiscordConstants.BUTRLinkedMods, "Linked Mods", "Minimal amount of linked mods required", DiscordGlobalMetadataType.INTEGER_GREATER_THAN_OR_EQUAL),
        ], ct);
        return result ? Result.Success() : new FailureException("Failed to update Discord's global role-connection metadata!");
    }
}