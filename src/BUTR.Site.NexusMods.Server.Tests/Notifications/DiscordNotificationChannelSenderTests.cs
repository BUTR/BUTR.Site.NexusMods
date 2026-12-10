using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Options;
using BUTR.Site.NexusMods.Application.Notifications.Channels;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.Notifications;

public sealed class DiscordNotificationChannelSenderTests
{
    private const string Link = "View it: https://report.butr.link/ABCDEF";

    [Fact]
    public void BuildContent_ShortMessage_IsUnchanged()
    {
        var content = DiscordNotificationChannelSender.BuildContent(new NotificationMessage("Subject", "Body"));

        Assert.Equal("**Subject**\nBody", content);
    }

    [Fact]
    public void BuildContent_ExactlyAtLimit_IsUnchanged()
    {
        var body = new string('x', DiscordNotificationChannelSender.MaxContentLength - "**S**\n".Length);

        var content = DiscordNotificationChannelSender.BuildContent(new NotificationMessage("S", body));

        Assert.Equal(DiscordNotificationChannelSender.MaxContentLength, content.Length);
        Assert.EndsWith("x", content, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildContent_LongException_IsTruncatedToLimitAndKeepsLeadingLink()
    {
        var body = $"{Link}\nException: {new string('e', 10_000)}";

        var content = DiscordNotificationChannelSender.BuildContent(new NotificationMessage("New crash report", body));

        Assert.Equal(DiscordNotificationChannelSender.MaxContentLength, content.Length);
        Assert.Contains(Link, content, StringComparison.Ordinal);
        Assert.EndsWith("\u2026", content, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildContent_DoesNotSplitSurrogatePair()
    {
        var prefix = "**S**\n";
        // Places a surrogate pair across the cut point.
        var body = new string('x', DiscordNotificationChannelSender.MaxContentLength - 2 - prefix.Length) + "\U0001F600" + new string('y', 100);

        var content = DiscordNotificationChannelSender.BuildContent(new NotificationMessage("S", body));

        Assert.True(content.Length <= DiscordNotificationChannelSender.MaxContentLength);
        Assert.False(char.IsHighSurrogate(content[^2]), "a lone high surrogate precedes the ellipsis");
        Assert.EndsWith("\u2026", content, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("@everyone", "\\@everyone")]
    [InlineData("<@123456789>", "\\<\\@123456789>")]
    [InlineData("[click me](https://evil.example/x)", "\\[click me\\](https://evil.example/x)")]
    [InlineData("**bold** _it_ ~~s~~ `c` ||spoiler||", "\\*\\*bold\\*\\* \\_it\\_ \\~\\~s\\~\\~ \\`c\\` \\|\\|spoiler\\|\\|")]
    [InlineData("# heading\n> quote\n- item", "\\# heading\n\\> quote\n\\- item")]
    [InlineData("a-b > c # d", "a-b > c # d")]
    [InlineData("C:\\path", "C:\\\\path")]
    [InlineData("View it: https://report.butr.link/AB_CD*1", "View it: https://report.butr.link/AB_CD*1")]
    public void Escape_ShowsUserTextLiterally_KeepsBareUrls(string text, string expected) =>
        Assert.Equal(expected, DiscordMarkdown.Escape(text));

    [Fact]
    public void BuildContent_EscapesSubjectAndBody()
    {
        var content = DiscordNotificationChannelSender.BuildContent(new NotificationMessage("Hi @here", "module id(s) you use: <@&42>, [x](https://e.example)"));

        Assert.Equal("**Hi \\@here**\nmodule id(s) you use: \\<\\@&42>, \\[x\\](https://e.example)", content);
    }

    [Fact]
    public void BuildContent_LimitHoldsAfterEscaping_AndNoEscapeIsCutInHalf()
    {
        // Every '*' doubles once escaped; the cut lands on an escape pair.
        var content = DiscordNotificationChannelSender.BuildContent(new NotificationMessage("S", new string('*', 5000)));

        Assert.Equal(DiscordNotificationChannelSender.MaxContentLength - 1, content.Length);
        Assert.EndsWith("\\*\u2026", content, StringComparison.Ordinal);
    }

    private static (DiscordNotificationChannelSender Sender, List<string> Bodies) RecordingSender(AppUserEntity user, string? discordUserId = null)
    {
        var bodies = new List<string>();
        var http = new HttpClient(new StubHttpMessageHandler(request =>
        {
            bodies.Add(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            var response = new HttpResponseMessage(System.Net.HttpStatusCode.OK);
            if (request.RequestUri!.AbsolutePath.EndsWith("/users/@me/channels", StringComparison.Ordinal))
                response.Content = new StringContent("{\"id\":\"555\"}", System.Text.Encoding.UTF8, "application/json");
            return response;
        }))
        { BaseAddress = new Uri("https://discord.com/api/") };
        var options = Microsoft.Extensions.Options.Options.Create(new DiscordOptions { ClientId = "id", ClientSecret = "secret", RedirectUri = "https://example.invalid/", BotToken = "bot" });
        var factory = new Mock<IUnitOfWorkFactory>();
        if (discordUserId is not null)
        {
            var unitOfRead = new Mock<IUnitOfRead>();
            unitOfRead.Setup(x => x.Query<IntegrationEntity>()).Returns(new AsyncQueryable<IntegrationEntity>(new[]
            {
                IntegrationEntity.Create(IntegrationType.Discord, BUTR.Site.NexusMods.Domain.Primitives.IntegrationUserId.From(discordUserId), user.Id, Array.Empty<byte>(), Instant.FromUtc(2026, 1, 1, 0, 0)),
            }));
            factory.Setup(x => x.CreateUnitOfRead(It.IsAny<BUTR.Site.NexusMods.Domain.Primitives.TenantId>())).Returns(unitOfRead.Object);
        }
        return (new DiscordNotificationChannelSender(new DiscordClient(http, options, TimeProvider.System), factory.Object, NullLogger<DiscordNotificationChannelSender>.Instance), bodies);
    }

    [Fact]
    public async Task Webhook_Payload_SuppressesAllMentions()
    {
        var user = AppUserEntity.Register(Instant.FromUtc(2026, 1, 1, 0, 0));
        user.SetDiscordNotificationDelivery(DiscordNotificationMode.Webhook, "https://discord.com/api/webhooks/1/x");
        var (sender, bodies) = RecordingSender(user);

        Assert.Equal(NotificationSendResult.Sent, await sender.SendAsync(user, new NotificationMessage("S", "@everyone"), CancellationToken.None));

        using var payload = System.Text.Json.JsonDocument.Parse(Assert.Single(bodies));
        Assert.Equal("**S**\n\\@everyone", payload.RootElement.GetProperty("content").GetString());
        Assert.Equal(0, payload.RootElement.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength());
    }

    [Fact]
    public async Task DirectMessage_Payload_SuppressesAllMentions()
    {
        var user = AppUserEntity.Register(Instant.FromUtc(2026, 1, 1, 0, 0));
        var (sender, bodies) = RecordingSender(user, discordUserId: "424242");

        Assert.Equal(NotificationSendResult.Sent, await sender.SendAsync(user, new NotificationMessage("S", "<@1>"), CancellationToken.None));

        Assert.Equal(2, bodies.Count); // open the DM channel, then post
        using var payload = System.Text.Json.JsonDocument.Parse(bodies[1]);
        Assert.Equal("**S**\n\\<\\@1>", payload.RootElement.GetProperty("content").GetString());
        Assert.Equal(0, payload.RootElement.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength());
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }
    }

    private static (DiscordNotificationChannelSender Sender, AppUserEntity User) HangingWebhookSender()
    {
        var httpClient = new HttpClient(new HangingHandler()) { Timeout = TimeSpan.FromMilliseconds(100) };
        var options = Microsoft.Extensions.Options.Options.Create(new DiscordOptions { ClientId = "id", ClientSecret = "secret", RedirectUri = "https://example.invalid/", BotToken = "bot" });
        var client = new DiscordClient(httpClient, options, TimeProvider.System);
        var user = AppUserEntity.Register(Instant.FromUtc(2026, 1, 1, 0, 0));
        user.SetDiscordNotificationDelivery(DiscordNotificationMode.Webhook, "https://discord.com/api/webhooks/1/x");
        var sender = new DiscordNotificationChannelSender(client, Mock.Of<IUnitOfWorkFactory>(), NullLogger<DiscordNotificationChannelSender>.Instance);
        return (sender, user);
    }

    [Fact]
    public async Task SendAsync_HttpTimeout_IsAFailedSend()
    {
        // HttpClient reports its own timeout as a cancellation the caller never asked for.
        var (sender, user) = HangingWebhookSender();

        var result = await sender.SendAsync(user, new NotificationMessage("S", "B"), CancellationToken.None);

        Assert.Equal(NotificationSendResult.Failed, result);
    }

    [Fact]
    public async Task SendAsync_CallerCancelled_Propagates()
    {
        var (sender, user) = HangingWebhookSender();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.SendAsync(user, new NotificationMessage("S", "B"), cts.Token));
    }
}