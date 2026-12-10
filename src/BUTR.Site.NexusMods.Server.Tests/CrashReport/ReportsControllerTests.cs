using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReport;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Moq;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class ReportsControllerTests
{
    private sealed class Accessor : ITenantContextAccessor
    {
        public TenantId Current { get; set; } = TenantId.Error;
    }

    private static (ReportsController Controller, Accessor Accessor, Mock<IQueryDispatcher> Dispatcher) Create(string? html, string? tenantHeader, string? queryString = null)
    {
        var accessor = new Accessor();
        var dispatcher = new Mock<IQueryDispatcher>();
        dispatcher
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<string>>(), It.IsAny<CancellationToken>()))
            .Returns(() => new ValueTask<Result<string?>>(new Result<string?> { Value = html, Error = null }));

        var httpContext = new DefaultHttpContext();
        if (tenantHeader is not null)
            httpContext.Request.Headers["Tenant"] = tenantHeader;
        if (queryString is not null)
            httpContext.Request.QueryString = new QueryString(queryString);

        var controller = new ReportsController(dispatcher.Object, accessor)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
        return (controller, accessor, dispatcher);
    }

    [Fact]
    public void ResolveTenant_HeaderWins_AndIsLeftToTheAccessMiddleware()
    {
        Assert.Equal((TenantId.Bannerlord, (int?) null), ReportsController.ResolveTenant(TenantId.Bannerlord, 2));
        Assert.Equal((TenantId.Rimworld, (int?) null), ReportsController.ResolveTenant(TenantId.Rimworld, null));
    }

    [Fact]
    public void ResolveTenant_RejectsUnknownHeader()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, ReportsController.ResolveTenant(TenantId.Error, 1).StatusCode);
    }

    [Fact]
    public void ResolveTenant_QueryServesPublicTenantsOnly()
    {
        Assert.Equal((TenantId.Bannerlord, (int?) null), ReportsController.ResolveTenant(null, 1));
        Assert.Equal(StatusCodes.Status403Forbidden, ReportsController.ResolveTenant(null, 2).StatusCode);
    }

    [Theory]
    [InlineData("2AE0EA", true)]
    [InlineData("A1B2C3D4E5F60718", true)]
    [InlineData("getallfilenames#", false)]
    [InlineData("getallfilenames?x=1", false)]
    [InlineData("../x", false)]
    [InlineData("a/b", false)]
    [InlineData("", false)]
    public void IsFileIdShape_AcceptsOnlyAlphanumericIds(string id, bool expected)
    {
        Assert.Equal(expected, ReportsController.IsFileIdShape(id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData((byte) 0)]
    [InlineData((byte) 99)]
    [InlineData((byte) 255)]
    public void ResolveTenant_RejectsMissingOrUnknownQuery(byte? query)
    {
        Assert.Equal(StatusCodes.Status400BadRequest, ReportsController.ResolveTenant(null, query).StatusCode);
    }

    [Fact]
    public async Task GetAllAsync_ServesHtmlForQueryTenant()
    {
        var (controller, accessor, dispatcher) = Create("<html>report</html>", null);

        var result = await controller.GetAllAsync(CrashReportFileId.From("2AE0EA"), 1, CancellationToken.None);

        var content = Assert.IsType<ContentResult>(result.Result);
        Assert.Equal("text/html", content.ContentType);
        Assert.Equal("<html>report</html>", content.Content);
        Assert.Equal(TenantId.Bannerlord, accessor.Current);
        dispatcher.Verify(x => x.QueryAsync(It.Is<GetCrashReportQuery>(q => q.Id == CrashReportFileId.From("2AE0EA")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAllAsync_UsesTenantHeader()
    {
        var (controller, accessor, _) = Create("<html>report</html>", "1");

        var result = await controller.GetAllAsync(CrashReportFileId.From("2AE0EA"), null, CancellationToken.None);

        Assert.IsType<ContentResult>(result.Result);
        Assert.Equal(TenantId.Bannerlord, accessor.Current);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsNotFoundForMissingReport()
    {
        var (controller, _, _) = Create(null, null);

        var result = await controller.GetAllAsync(CrashReportFileId.From("2AE0EA"), 1, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task GetAllAsync_ServesReportSandboxed()
    {
        var (controller, _, _) = Create("<html>report</html>", null, "?tenant=1");

        await controller.GetAllAsync(CrashReportFileId.From("2AE0EA"), 1, CancellationToken.None);

        var headers = controller.HttpContext.Response.Headers;
        var csp = headers.ContentSecurityPolicy.ToString();
        Assert.StartsWith("sandbox", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("allow-same-origin", csp, StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("script-src 'unsafe-inline' https://cdn.jsdelivr.net;", csp, StringComparison.Ordinal);
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
    }

    [Theory]
    [InlineData("?tenant=1%00")]
    [InlineData("?tenant=1&tenant=1")]
    [InlineData("?tenant=1&tenant=2")]
    [InlineData("?tenant=%201")]
    [InlineData("?tenant=0001")]
    public async Task GetAllAsync_RejectsJunkTenantQuery(string queryString)
    {
        var (controller, _, dispatcher) = Create("<html>report</html>", null, queryString);

        var result = await controller.GetAllAsync(CrashReportFileId.From("2AE0EA"), 1, CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        dispatcher.Verify(x => x.QueryAsync(It.IsAny<IAppQuery<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
