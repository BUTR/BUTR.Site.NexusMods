using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Notifications.Commands.UpdateNotificationPreferences;

internal sealed class UpdateNotificationPreferencesCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<UpdateNotificationPreferencesCommand>
{
    public async ValueTask<Result> Handle(UpdateNotificationPreferencesCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;

        var discordMode = Enum.Parse<DiscordNotificationMode>(command.DiscordMode, ignoreCase: true);

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var user = await unitOfWrite.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .FirstOrThrowAsync(x => x.Id == userId, "User not found", ct);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            user.SetDiscordNotificationDelivery(discordMode, command.DiscordWebhookUrl);

            foreach (var item in command.Preferences)
            {
                var type = item.Type;
                if (type == NotificationType.None)
                    continue;

                var channels = NotificationChannel.None;
                if (item.Email) channels |= NotificationChannel.Email;
                if (item.Discord) channels |= NotificationChannel.Discord;

                await unitOfWrite.AddOrUpdateAsync(
                    UserNotificationPreferenceEntity.Create(userId, type, channels),
                    static (db, ins) => new()
                    {
                        UserId = db.UserId,
                        Type = db.Type,
                        Channels = ins.Channels,
                    }, ct2);
            }

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}