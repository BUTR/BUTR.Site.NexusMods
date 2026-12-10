using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.GitHub;
using BUTR.Site.NexusMods.Application.GitHub.Commands.ReceiveMergedPullRequestWebhook;
using BUTR.Site.NexusMods.Application.GitHub.Options;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Server.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Moq;

using System.Security.Cryptography;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.GitHub;

public sealed class GitHubWebhookControllerTests
{
    private const string Secret = "supersecret-webhook-key";
    private static readonly byte[] MergedBody = Encoding.UTF8.GetBytes("""
        {"action":"closed","pull_request":{"number":7,"title":"fixes fp:abc","body":null,"merged":true,"merged_at":"2026-12-01T10:00:00Z"},"repository":{"id":42,"full_name":"owner/repo"}}
        """);

    private static (GitHubWebhookController Controller, Mock<ICommandDispatcher> Dispatcher) Create(string? deliveryHeader)
    {
        var dispatcher = new Mock<ICommandDispatcher>();
        dispatcher.Setup(x => x.SendAsync(It.IsAny<IAppCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());

        var options = Microsoft.Extensions.Options.Options.Create(new GitHubOptions
        {
            ClientId = "id",
            ClientSecret = "secret",
            RedirectUri = "https://localhost",
            WebhookSecret = Secret,
        });

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Body = new MemoryStream(MergedBody);
        httpContext.Request.Headers["X-GitHub-Event"] = "pull_request";
        httpContext.Request.Headers[GitHubWebhookSignature.HeaderName] =
            "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), MergedBody));
        if (deliveryHeader is not null)
            httpContext.Request.Headers["X-GitHub-Delivery"] = deliveryHeader;

        var controller = new GitHubWebhookController(dispatcher.Object, options)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
        return (controller, dispatcher);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task ReceiveAsync_RejectsMissingOrInvalidDeliveryId(string? deliveryHeader)
    {
        var (controller, dispatcher) = Create(deliveryHeader);

        var result = await controller.ReceiveAsync(CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
        dispatcher.Verify(x => x.SendAsync(It.IsAny<IAppCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReceiveAsync_DispatchesWithDeliveryId()
    {
        var deliveryId = Guid.NewGuid();
        var (controller, dispatcher) = Create(deliveryId.ToString());

        var result = await controller.ReceiveAsync(CancellationToken.None);

        Assert.IsType<OkResult>(result);
        dispatcher.Verify(x => x.SendAsync(
            It.Is<ReceiveGitHubMergedPullRequestWebhookCommand>(c => c.DeliveryId == deliveryId && c.RepositoryId == 42 && c.PullRequestNumber == 7),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
