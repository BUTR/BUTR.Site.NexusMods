using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System.Security.Cryptography;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class AppUserEntity : EntityWithEvents
{
    private static readonly Duration EmailConfirmationLifetime = Duration.FromDays(1);

    public static AppUserEntity Register(Instant now, string? username = null, string? email = null)
    {
        var user = new AppUserEntity { Id = AppUserId.From(Guid.CreateVersion7()), Username = UsernameRules.Sanitize(username) };
        if (!string.IsNullOrWhiteSpace(email))
            user.ChangeEmail(email, now);
        return user;
    }

    public static AppUserEntity Create(AppUserId userId) => new()
    {
        Id = userId,
    };

    [IsIdentity]
    public required AppUserId Id { get; init; }

    public string? Username { get; set; }

    public string? Email { get; set; }
    public bool EmailConfirmed { get; set; }
    public string? EmailConfirmationToken { get; set; }
    public Instant? EmailConfirmationSentAt { get; set; }

    public DiscordNotificationMode DiscordNotificationMode { get; private set; } = DiscordNotificationMode.DirectMessage;
    public string? DiscordWebhookUrl { get; private set; }

    public void SetDiscordNotificationDelivery(DiscordNotificationMode mode, string? webhookUrl)
    {
        if (mode == DiscordNotificationMode.Webhook && string.IsNullOrWhiteSpace(webhookUrl))
            throw new InvalidInputException("A webhook URL is required for webhook delivery.");
        DiscordNotificationMode = mode;
        DiscordWebhookUrl = string.IsNullOrWhiteSpace(webhookUrl) ? null : webhookUrl.Trim();
    }

    // Bumped whenever anything baked into the auth token changes (integrations, roles, owned tenants,
    // username, email, email-confirmed).
    public int MetadataVersion { get; private set; }

    // Bumped to hard-revoke every token the user currently holds
    public int TokenGeneration { get; private set; }

    public bool IsSuperAdmin { get; private set; }

    public void BumpMetadataVersion()
    {
        MetadataVersion++;
        AddDomainEvent(new UserTokenStateChangedEvent(Id));
    }

    public void RevokeAllTokens()
    {
        TokenGeneration++;
        AddDomainEvent(new UserTokenStateChangedEvent(Id));
    }

    public void ChangeUsername(string username)
    {
        if (UsernameRules.GetError(username) is { } error)
            throw new InvalidInputException(error);
        Username = username.Trim();
    }

    public void ChangeEmail(string email, Instant now)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new InvalidInputException("Email cannot be empty.");
        var trimmed = email.Trim();
        var token = GenerateConfirmationToken();
        Email = trimmed;
        EmailConfirmed = false;
        EmailConfirmationToken = token;
        EmailConfirmationSentAt = now;
        AddDomainEvent(new EmailConfirmationRequestedEvent(Id));
    }

    public void RefreshEmailConfirmation(Instant now)
    {
        if (string.IsNullOrWhiteSpace(Email))
            throw new InvalidInputException("No email to confirm.");
        if (EmailConfirmed)
            throw new InvalidInputException("Email is already confirmed.");
        var token = GenerateConfirmationToken();
        EmailConfirmationToken = token;
        EmailConfirmationSentAt = now;
        AddDomainEvent(new EmailConfirmationRequestedEvent(Id));
    }

    public void ConfirmEmail(string token, Instant now)
    {
        if (EmailConfirmed)
            return;
        if (string.IsNullOrWhiteSpace(EmailConfirmationToken) || !string.Equals(EmailConfirmationToken, token, StringComparison.Ordinal))
            throw new InvalidInputException("Invalid confirmation token.");
        if (EmailConfirmationSentAt is { } sentAt && now - sentAt > EmailConfirmationLifetime)
            throw new InvalidInputException("Confirmation link has expired. Please request a new one.");
        EmailConfirmed = true;
        EmailConfirmationToken = null;
    }

    /// <summary>An address awaits confirmation and its link has not expired, so sending the link is still useful.</summary>
    public bool HasPendingEmailConfirmation(Instant now) =>
        !EmailConfirmed
        && !string.IsNullOrWhiteSpace(Email)
        && !string.IsNullOrWhiteSpace(EmailConfirmationToken)
        && (EmailConfirmationSentAt is not { } sentAt || now - sentAt <= EmailConfirmationLifetime);

    private static string GenerateConfirmationToken() => CrockfordBase32.Encode(RandomNumberGenerator.GetBytes(20));

    public void LinkModule(TenantId tenant, ModuleId moduleId, AppUserToModuleLinkType linkType, AppUserId? createdBy = null, Instant? createdAt = null)
    {
        if (!Enum.IsDefined(linkType))
            throw new InvalidInputException($"Unknown link type '{linkType}'.");

        if (_linkedModules.Any(x => x.TenantId == tenant && x.ModuleId == moduleId && x.LinkType == linkType))
            return;

        _linkedModules.Add(AppUserLinkedModuleEntity.Create(tenant, Id, moduleId, linkType, createdBy, createdAt));
    }

    public void UnlinkModule(TenantId tenant, ModuleId moduleId, AppUserToModuleLinkType linkType) =>
        _linkedModules.RemoveAll(x => x.TenantId == tenant && x.ModuleId == moduleId && x.LinkType == linkType);

    public void LinkMod(TenantId tenant, ModId modId, AppUserToModLinkType linkType, AppUserId? createdBy = null, Instant? createdAt = null)
    {
        if (!Enum.IsDefined(linkType))
            throw new InvalidInputException($"Unknown link type '{linkType}'.");

        if (_linkedMods.Any(x => x.TenantId == tenant && x.ModId == modId && x.LinkType == linkType))
            return;

        _linkedMods.Add(AppUserLinkedModEntity.Create(tenant, Id, modId, linkType, createdBy, createdAt));
    }

    public void UnlinkMod(TenantId tenant, ModId modId, AppUserToModLinkType linkType) =>
        _linkedMods.RemoveAll(x => x.TenantId == tenant && x.ModId == modId && x.LinkType == linkType);

    public void UnlinkMod(TenantId tenant, ModId modId) =>
        _linkedMods.RemoveAll(x => x.TenantId == tenant && x.ModId == modId);

    private readonly List<AppUserCrashReportFeedbackEntity> _crashReportFeedback = [];
    public IReadOnlyCollection<AppUserCrashReportFeedbackEntity> CrashReportFeedback => _crashReportFeedback;

    private readonly List<AppUserLinkedModEntity> _linkedMods = [];
    public IReadOnlyCollection<AppUserLinkedModEntity> LinkedMods => _linkedMods;

    private readonly List<AppUserLinkedModuleEntity> _linkedModules = [];
    public IReadOnlyCollection<AppUserLinkedModuleEntity> LinkedModules => _linkedModules;

    private readonly List<IntegrationEntity> _integrations = [];
    public IReadOnlyCollection<IntegrationEntity> Integrations => _integrations;

    private readonly List<UserNotificationPreferenceEntity> _notificationPreferences = [];
    public IReadOnlyCollection<UserNotificationPreferenceEntity> NotificationPreferences => _notificationPreferences;

    private readonly List<AppUserRevokedTokenEntity> _revokedTokens = [];
    public IReadOnlyCollection<AppUserRevokedTokenEntity> RevokedTokens => _revokedTokens;
}