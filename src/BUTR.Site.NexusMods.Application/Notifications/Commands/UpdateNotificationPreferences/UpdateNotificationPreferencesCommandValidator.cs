using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Notifications.Commands.UpdateNotificationPreferences;

[ScopedService<IValidator<UpdateNotificationPreferencesCommand>>]
internal sealed class UpdateNotificationPreferencesCommandValidator : AbstractValidator<UpdateNotificationPreferencesCommand>
{
    public UpdateNotificationPreferencesCommandValidator()
    {
        RuleFor(x => x.DiscordMode)
            .Must(x => Enum.TryParse<DiscordNotificationMode>(x, ignoreCase: true, out _))
            .WithMessage(x => $"Unknown Discord delivery mode '{x.DiscordMode}'.");

        RuleFor(x => x.DiscordWebhookUrl)
            .Must(IsDiscordWebhookUrl)
            .When(x => Enum.TryParse<DiscordNotificationMode>(x.DiscordMode, ignoreCase: true, out var mode) && mode == DiscordNotificationMode.Webhook)
            .WithMessage("A valid Discord webhook URL is required for webhook delivery.");
    }

    private static bool IsDiscordWebhookUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        (IsHost(uri.Host, "discord.com") || IsHost(uri.Host, "discordapp.com")) &&
        uri.AbsolutePath.Contains("/webhooks/", StringComparison.OrdinalIgnoreCase);

    private static bool IsHost(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
}