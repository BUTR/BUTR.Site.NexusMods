using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportDiagnostics;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Models.CrashReports;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Server.Controllers;
using BUTR.Site.NexusMods.Server.RateLimiting;
using BUTR.Site.NexusMods.Server.Utils.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

using Moq;

using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportsAnalyzerControllerTests
{
    private static readonly CrashReportDiagnosticsModel Diagnostics = new()
    {
        Suggestions = new List<GenericSuggestedFix>(),
        ModuleSuggestions = new List<ModuleSuggestedFix>
        {
            new() { ModuleId = ModuleId.From("Bannerlord.Harmony"), Type = ModuleSuggestedFixType.Update },
        },
        ModuleUpdates = new List<ModuleUpdate>(),
    };

    private static (CrashReportsAnalyzerController Controller, Mock<IQueryDispatcher> Dispatcher) Create(string body)
    {
        var dispatcher = new Mock<IQueryDispatcher>();
        dispatcher
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<CrashReportDiagnosticsModel>>(), It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<Result<CrashReportDiagnosticsModel?>>(Diagnostics));

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));

        var controller = new CrashReportsAnalyzerController(dispatcher.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
        return (controller, dispatcher);
    }

    // Mirrors the MVC options in Program.Configure.
    private static Microsoft.Extensions.Options.IOptions<JsonOptions> MvcJsonOptions()
    {
        var options = new JsonOptions();
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        return Microsoft.Extensions.Options.Options.Create(options);
    }

    [Theory]
    [InlineData("""{"id":"x","version":14,"modules":[]}""", 14)]
    [InlineData("""{"Version":13}""", 13)]
    [InlineData("""{"version":15}""", 14)]
    [InlineData("""{"exception":{"inner":{"inner":{"type":"A"}},"list":[1,{"version":1}]},"version":14}""", 14)]
    public void TryGetLegacyVersion_ReadsTopLevelVersion(string body, byte expected)
    {
        Assert.True(CrashReportsAnalyzerController.TryGetLegacyVersion(Encoding.UTF8.GetBytes(body), out var version));
        Assert.Equal(expected, version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"id":"x"}""")]
    [InlineData("""{"version":"14"}""")]
    [InlineData("""{"version":12}""")]
    [InlineData("""{"version":0}""")]
    [InlineData("""{"version":300}""")]
    [InlineData("""{"version":14""")]
    public void TryGetLegacyVersion_RejectsMissingOrInvalidVersion(string body)
    {
        Assert.False(CrashReportsAnalyzerController.TryGetLegacyVersion(Encoding.UTF8.GetBytes(body), out _));
    }

    [Fact]
    public async Task Diagnostics_RejectsVersionZero()
    {
        var (controller, dispatcher) = Create("content");

        var result = await controller.Diagnostics(0, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        dispatcher.Verify(x => x.QueryAsync(It.IsAny<IAppQuery<CrashReportDiagnosticsModel>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Diagnostics_DispatchesVersionAndRawBody()
    {
        var (controller, dispatcher) = Create("<html>report</html>");

        var result = await controller.Diagnostics(12, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        dispatcher.Verify(x => x.QueryAsync(
            It.Is<GetCrashReportDiagnosticsQuery>(q => q.Version == 12 && Encoding.UTF8.GetString(q.Content.ToArray()) == "<html>report</html>"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DiagnosticsLegacy_MapsBodyVersionAndWritesCamelCaseEnums()
    {
        const string body = """{"id":"abc","version":14,"modules":[]}""";
        var (controller, dispatcher) = Create(body);

        var result = await controller.DiagnosticsLegacy(MvcJsonOptions(), CancellationToken.None);

        var json = Assert.IsType<JsonResult>(result);
        dispatcher.Verify(x => x.QueryAsync(
            It.Is<GetCrashReportDiagnosticsQuery>(q => q.Version == 14 && Encoding.UTF8.GetString(q.Content.ToArray()) == body),
            It.IsAny<CancellationToken>()), Times.Once);

        var serialized = JsonSerializer.Serialize(json.Value, (JsonSerializerOptions) json.SerializerSettings!);
        Assert.Contains("\"moduleSuggestions\":[{\"moduleId\":\"Bannerlord.Harmony\",\"type\":\"update\"}]", serialized);
    }

    [Fact]
    public async Task DiagnosticsLegacy_RejectsBodyWithoutVersion()
    {
        var (controller, dispatcher) = Create("raw crash report text");

        var result = await controller.DiagnosticsLegacy(MvcJsonOptions(), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        dispatcher.Verify(x => x.QueryAsync(It.IsAny<IAppQuery<CrashReportDiagnosticsModel>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void CreateLegacyJsonOptions_LeavesSourceOptionsUnchanged()
    {
        var source = MvcJsonOptions().Value.JsonSerializerOptions;

        var legacy = CrashReportsAnalyzerController.CreateLegacyJsonOptions(source);

        Assert.Equal("\"Update\"", JsonSerializer.Serialize(ModuleSuggestedFixType.Update, source));
        Assert.Equal("\"update\"", JsonSerializer.Serialize(ModuleSuggestedFixType.Update, legacy));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("?other=1", true)]
    [InlineData("?version=14", false)]
    [InlineData("?Version=", false)]
    public void QueryParameterAbsent_AcceptsOnlyWithoutTheParameter(string query, bool expected)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.QueryString = new QueryString(query);
        var context = new ActionConstraintContext { RouteContext = new RouteContext(httpContext) };

        Assert.Equal(expected, new QueryParameterAbsentAttribute("version").Accept(context));
    }

    private sealed class OversizedBody : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge);
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Diagnostics_BodyOverTheLimit_Answers413WithoutDispatching()
    {
        var (controller, dispatcher) = Create(string.Empty);
        controller.HttpContext.Request.Body = new OversizedBody();

        var result = await controller.Diagnostics(12, CancellationToken.None);
        var legacy = await controller.DiagnosticsLegacy(MvcJsonOptions(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status413PayloadTooLarge, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, Assert.IsType<ObjectResult>(legacy).StatusCode);
        dispatcher.Verify(x => x.QueryAsync(It.IsAny<IAppQuery<CrashReportDiagnosticsModel>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Diagnostics_IsRateLimitedAndCappedAtTheIngestSize()
    {
        var type = typeof(CrashReportsAnalyzerController);

        Assert.Equal(RateLimitPolicies.CrashReportDiagnostics, type.GetCustomAttribute<EnableRateLimitingAttribute>()!.PolicyName);
        Assert.Equal(CrashReportLimits.MaxContentLength, type.GetCustomAttribute<RequestSizeLimitAttribute>() is { } limit ? GetBytes(limit) : -1);
    }

    private static long GetBytes(RequestSizeLimitAttribute attribute) =>
        ((Microsoft.AspNetCore.Http.Metadata.IRequestSizeLimitMetadata) attribute).MaxRequestBodySize ?? -1;

    [Theory]
    [InlineData(typeof(CrashReportsAnalyzerController), nameof(CrashReportsAnalyzerController.DiagnosticsLegacy), "~/api/v1/crash-reports-analyzer/diagnostics")]
    [InlineData(typeof(ModsAnalyzerController), nameof(ModsAnalyzerController.CompatibilityScoresLegacy), "~/api/v1/mods-analyzer/compatibility-scores")]
    public void LegacyAliases_KeepOldRouteAndStayOutOfOpenApi(Type controller, string action, string template)
    {
        var method = controller.GetMethod(action)!;

        Assert.Equal(template, method.GetCustomAttribute<HttpPostAttribute>()!.Template);
        Assert.True(method.GetCustomAttribute<ApiExplorerSettingsAttribute>()!.IgnoreApi);
    }
}
