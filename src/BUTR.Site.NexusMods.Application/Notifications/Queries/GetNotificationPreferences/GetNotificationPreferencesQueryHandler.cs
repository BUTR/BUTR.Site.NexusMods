using BUTR.Site.NexusMods.Application.Notifications.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Notifications.Queries.GetNotificationPreferences;

internal sealed class GetNotificationPreferencesQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetNotificationPreferencesQuery, NotificationPreferencesModel>
{
    public async ValueTask<Result<NotificationPreferencesModel?>> Handle(GetNotificationPreferencesQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);

        var user = await unitOfRead.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null)
            return new NotFoundException("User not found");

        var overrides = await unitOfRead.Query<UserNotificationPreferenceEntity>()
            .Where(x => x.UserId == userId)
            .ToDictionaryAsync(x => x.Type, x => x.Channels, ct);

        var discordLinked = await unitOfRead.Query<IntegrationEntity>()
            .AnyAsync(x => x.UserId == userId && x.IntegrationType == IntegrationType.Discord, ct);

        var items = NotificationDefaults.All.Select(type =>
        {
            var channels = overrides.TryGetValue(type, out var c) ? c : NotificationDefaults.Default(type);
            return new NotificationPreferenceItemModel
            {
                Type = type,
                Email = channels.HasFlag(NotificationChannel.Email),
                Discord = channels.HasFlag(NotificationChannel.Discord),
            };
        }).ToList();

        return new NotificationPreferencesModel
        {
            Preferences = items,
            DiscordMode = user.DiscordNotificationMode,
            DiscordWebhookUrl = user.DiscordWebhookUrl,
            EmailAvailable = !string.IsNullOrWhiteSpace(user.Email) && user.EmailConfirmed,
            DiscordLinked = discordLinked,
        };
    }
}