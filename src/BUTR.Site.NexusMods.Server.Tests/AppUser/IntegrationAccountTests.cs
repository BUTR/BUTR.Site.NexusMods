using BUTR.Site.NexusMods.Application.AppUser;
using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.NexusMods.Commands.RegisterViaApiKey;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Events;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.AspNetCore.DataProtection;

using Moq;

using NodaTime;

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Server.Tests.AppUser;

public sealed class IntegrationAccountTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 1, 1, 0, 0);

    private static SteamConfiguration Steam() => SteamConfiguration.Create(SteamUserId.From("76561197960287930"), "gabe", new Dictionary<string, string>());

    private static (IntegrationService Service, IDataProtectionProvider Provider) Service(IntegrationType type)
    {
        var provider = new EphemeralDataProtectionProvider();
        return (new IntegrationService(type, Mock.Of<IUnitOfWorkFactory>(), provider, TimeProvider.System), provider);
    }

    private static IntegrationEntity Row(IntegrationType type, AppUserId owner, byte[] blob) =>
        IntegrationEntity.Create(type, IntegrationUserId.From("76561197960287930"), owner, blob, Now);

    private static byte[] Protect<T>(IDataProtectionProvider provider, IntegrationType type, AppUserId owner, T value, JsonTypeInfo<T> typeInfo) =>
        provider.CreateProtector($"{type}:{owner}").Protect(JsonSerializer.SerializeToUtf8Bytes(value, typeInfo));

    // The race left rows owned by one user holding a blob protected for another; reads must degrade, not throw.
    [Fact]
    public void Decrypt_BlobProtectedForAnotherUser_ReturnsNull()
    {
        var (service, provider) = Service(IntegrationType.Steam);
        var owner = AppUserId.From(Guid.NewGuid());
        var other = AppUserId.From(Guid.NewGuid());

        var row = Row(IntegrationType.Steam, owner, Protect(provider, IntegrationType.Steam, other, Steam(), SerializerContext.Default.SteamConfiguration));

        Assert.Null(service.DecryptConfiguration(row, SerializerContext.Default.SteamConfiguration));
    }

    // Merge and detach move a row to a new owner; its blob must be re-protected for that owner.
    [Fact]
    public void Reprotect_MakesTheBlobReadableForTheNewOwner()
    {
        var (service, provider) = Service(IntegrationType.Steam);
        var source = AppUserId.From(Guid.NewGuid());
        var target = AppUserId.From(Guid.NewGuid());
        var row = Row(IntegrationType.Steam, source, Protect(provider, IntegrationType.Steam, source, Steam(), SerializerContext.Default.SteamConfiguration));

        var reprotected = service.ReprotectConfiguration(row, target);
        Assert.NotNull(reprotected);

        var moved = Row(IntegrationType.Steam, target, reprotected);
        Assert.Equal("gabe", service.DecryptConfiguration(moved, SerializerContext.Default.SteamConfiguration)?.Name);
    }

    [Fact]
    public void Reprotect_UnreadableBlob_ReturnsNull()
    {
        var (service, _) = Service(IntegrationType.Steam);

        Assert.Null(service.ReprotectConfiguration(Row(IntegrationType.Steam, AppUserId.From(Guid.NewGuid()), new byte[] { 1, 2, 3 }), AppUserId.From(Guid.NewGuid())));
    }

    [Fact]
    public void RelinkMessage_NamesTheProvider()
    {
        Assert.Contains("Nexus Mods", IntegrationServiceExtensions.RelinkRequiredMessage(IntegrationType.NexusMods), StringComparison.Ordinal);
    }

    [Fact]
    public void SteamConfiguration_ProfileUrlIsTheCommunityProfileNotTheAvatar()
    {
        Assert.Equal("https://steamcommunity.com/profiles/76561197960287930", Steam().ProfileUrl);
    }

    [Theory]
    [InlineData(IntegrationType.NexusMods, "Nexus Mods")]
    [InlineData(IntegrationType.Steam, "Steam")]
    [InlineData(IntegrationType.Discord, "Discord")]
    [InlineData(IntegrationType.GitHub, "GitHub")]
    [InlineData(IntegrationType.GOG, "GOG")]
    public void Notifications_UseProviderDisplayNames(IntegrationType type, string name)
    {
        Assert.Equal($"{name} account linked", IntegrationNotificationEventHandler.LinkedMessage(type).Subject);
        Assert.Equal($"{name} account disconnected", IntegrationNotificationEventHandler.RemovedMessage(type).Subject);
        Assert.Equal($"{name} account detached", IntegrationNotificationEventHandler.DetachedMessage(type).Subject);
        Assert.Contains($"reconnect {name}.", IntegrationNotificationEventHandler.NeedsReauthMessage(type).PlainBody, StringComparison.Ordinal);
        Assert.DoesNotContain("NexusMods", IntegrationNotificationEventHandler.LinkedMessage(type).PlainBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Directory_PrefersTheUsernameOverTheExternalId()
    {
        var userId = AppUserId.From(Guid.NewGuid());
        var identities = new List<UserIdentityDirectory.Identity> { new(IntegrationType.Steam, "76561197960287930", null) };

        Assert.Equal("Aragas", UserIdentityDirectory.DisplayNameFor("Aragas", identities, userId));
        Assert.Equal("76561197960287930", UserIdentityDirectory.DisplayNameFor(null, identities, userId));
        Assert.Equal("76561197960287930", UserIdentityDirectory.DisplayNameFor("  ", identities, userId));
    }

    // Parallel registrations of one identity: the loser gets the ordinary "already registered" outcome and no token.
    [Fact]
    public async Task RegisterViaApiKey_LosingTheRace_ReturnsAlreadyRegistered()
    {
        var validated = new NexusModsValidateResponse(NexusModsUserId.From(42), NexusModsApiKey.From("key"), NexusModsUserName.From("user"), NexusModsUserEMail.From("user@example.com"), "https://www.nexusmods.com/users/42", false, false);

        var apiClient = new Mock<INexusModsApiClient>();
        apiClient.Setup(x => x.ValidateAPIKeyAsync(It.IsAny<NexusModsApiKey>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CredentialCheck<NexusModsValidateResponse>.Valid(validated));

        var integrationService = new Mock<IIntegrationService>();
        integrationService.Setup(x => x.HasIntegration(It.IsAny<IntegrationUserId>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        integrationService.Setup(x => x.RegisterUserAsync(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<IntegrationUserId>(), It.IsAny<NexusModsConfiguration>(),
                It.IsAny<JsonTypeInfo<NexusModsConfiguration>>(), It.IsAny<TenantId[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AppUserEntity?) null);

        var userInfoProvider = new Mock<IUserInfoProvider>(MockBehavior.Strict);

        var handler = new RegisterViaApiKeyCommandHandler(integrationService.Object, apiClient.Object, userInfoProvider.Object);
        var result = await handler.Handle(new RegisterViaApiKeyCommand(NexusModsApiKey.From("key"), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(RegisterViaApiKeyCommandHandler.AlreadyRegisteredMessage, result.Error!.Message);
    }

    // Deliberate: logout-everywhere bumps TokenGeneration, which revokes session tokens only. API keys are revoked
    // separately, so a key keeps authenticating after the bump.
    [Fact]
    public async Task LogoutEverywhere_LeavesApiKeysValid()
    {
        var userId = AppUserId.From(Guid.NewGuid());
        var user = AppUserEntity.Create(userId);
        user.RevokeAllTokens();
        user.RevokeAllTokens();

        var authenticator = new Mock<BUTR.Site.NexusMods.Application.Eventing.Services.IApiKeyAuthenticator>();
        authenticator.Setup(x => x.AuthenticateAsync("butr_key", It.IsAny<CancellationToken>())).ReturnsAsync(userId);

        var metadata = new Dictionary<string, string>
        {
            { BUTR.Site.NexusMods.Application.Authentication.Extensions.MetadataExtensions.TokenGenerationKey, user.TokenGeneration.ToString(System.Globalization.CultureInfo.InvariantCulture) },
        };
        var userInfoProvider = new Mock<IUserInfoProvider>();
        userInfoProvider.Setup(x => x.GetUserInfo(userId, It.IsAny<CancellationToken>())).ReturnsAsync(new Result<Dictionary<string, string>?> { Value = metadata, Error = null });

        var options = new Mock<Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions>>();
        options.Setup(x => x.Get(It.IsAny<string>())).Returns(new Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions());

        var handler = new BUTR.Site.NexusMods.Server.Authentication.ApiKeyAuthHandler(options.Object, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance,
            System.Text.Encodings.Web.UrlEncoder.Default, authenticator.Object, userInfoProvider.Object);

        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Headers[ApiKeyAuthenticationDefaults.HeaderName] = "butr_key";
        await handler.InitializeAsync(new Microsoft.AspNetCore.Authentication.AuthenticationScheme(ApiKeyAuthenticationDefaults.AuthenticationScheme, null, typeof(BUTR.Site.NexusMods.Server.Authentication.ApiKeyAuthHandler)), context);

        var result = await handler.AuthenticateAsync();

        Assert.Equal(2, user.TokenGeneration);
        Assert.True(result.Succeeded);
    }
}
