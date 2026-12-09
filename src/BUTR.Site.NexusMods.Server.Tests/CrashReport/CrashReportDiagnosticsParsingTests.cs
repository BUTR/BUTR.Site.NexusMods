using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportDiagnostics;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Server.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using System.Diagnostics;
using System.Net;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// The anonymous analyzer endpoint goes through the parsing service on its own slots and fails fast: a service that is
// down, busy or dies on the request is a 503 problem with Retry-After, never a wait.
public sealed class CrashReportDiagnosticsParsingTests
{
    private sealed class FakeParsingClient : IParsingClient
    {
        private readonly Func<byte, string, CrashReportParseResponse> _respond;
        public CrashReportParseOrigin? Origin;

        public FakeParsingClient(Func<byte, string, CrashReportParseResponse> respond) => _respond = respond;

        public Task<ModParseResponse> ParseNexusModsAsync(NexusModsParseRequest request, CancellationToken ct) => throw new NotSupportedException();

        public Task<ModParseResponse> ParseSteamWorkshopAsync(SteamWorkshopParseRequest request, CancellationToken ct) => throw new NotSupportedException();

        public Task<CrashReportParseResponse> ParseCrashReportAsync(byte version, ReadOnlyMemory<byte> content, CrashReportParseOrigin origin, CancellationToken ct)
        {
            Origin = origin;
            return Task.FromResult(_respond(version, Encoding.UTF8.GetString(content.Span)));
        }
    }

    private static GetCrashReportDiagnosticsQueryHandler Handler(IParsingClient client)
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<ICrashReportDiagnosticService>(TenantId.Bannerlord, new BannerlordCrashReportDiagnosticService(Mock.Of<IUnitOfWorkFactory>()));
        var tenant = new Mock<ITenantContextAccessor>();
        tenant.Setup(x => x.Current).Returns(TenantId.Bannerlord);
        return new GetCrashReportDiagnosticsQueryHandler(tenant.Object, services.BuildServiceProvider(), client, NullLogger<GetCrashReportDiagnosticsQueryHandler>.Instance, TimeProvider.System);
    }

    private static CrashReportParseResponse InProcess(byte version, string content) =>
        CrashReportParityTests.Read(version, content);

    [Fact]
    public async Task Report_IsParsedOnTheDiagnosticsSlots_AndAnalyzed()
    {
        var client = new FakeParsingClient(InProcess);

        var result = await Handler(client).Handle(new GetCrashReportDiagnosticsQuery(13, Encoding.UTF8.GetBytes(CrashReportParityTests.Fixture("v13.json"))), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CrashReportParseOrigin.Diagnostics, client.Origin);
        Assert.Contains(result.Value!.ModuleSuggestions, x => x.ModuleId == ModuleId.From("Bannerlord.ButterLib"));
    }

    [Fact]
    public async Task NulLadenReport_IsCleanedOnThisPathToo()
    {
        var content = CrashReportParityTests.Fixture("v13.json").Replace("\"sourceModuleId\": \"Bannerlord.ButterLib\"", "\"sourceModuleId\": \"Bannerlord.Butter\\u0000Lib\"");
        Assert.Contains("\\u0000", content);

        var result = await Handler(new FakeParsingClient(InProcess)).Handle(new GetCrashReportDiagnosticsQuery(13, Encoding.UTF8.GetBytes(content)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value!.ModuleSuggestions, x => x.ModuleId == ModuleId.From("Bannerlord.ButterLib"));
    }

    public static IEnumerable<object[]> Outages() => new[]
    {
        new object[] { new ParsingUnavailableException("The parsing service could not be reached.") },
        new object[] { new ParsingUnavailableException("Every slot for crash report diagnostics is in use.") },
        new object[] { new ParsingInterruptedException("The parsing service took the request but its answer broke off.", new HttpRequestException("reset")) },
    };

    [Theory]
    [MemberData(nameof(Outages))]
    public async Task ServiceDownOrBusy_IsServiceUnavailable(Exception outage)
    {
        var result = await Handler(new FakeParsingClient((_, _) => throw outage)).Handle(new GetCrashReportDiagnosticsQuery(14, Encoding.UTF8.GetBytes("{}")), CancellationToken.None);

        var error = Assert.IsType<ServiceUnavailableException>(result.Error);
        Assert.True(error.RetryAfter > TimeSpan.Zero);
    }

    [Theory]
    [InlineData("not a report")]
    public async Task UnparseableReport_IsInvalidInput(string content)
    {
        var result = await Handler(new FakeParsingClient(InProcess)).Handle(new GetCrashReportDiagnosticsQuery(14, Encoding.UTF8.GetBytes(content)), CancellationToken.None);

        Assert.IsType<InvalidInputException>(result.Error);
    }

    [Fact]
    public async Task UnreachableService_FailsWithinSeconds()
    {
        var http = new ParsingHttpClient(new HttpClient(new StubHttpMessageHandler(_ => throw new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused")))
        {
            BaseAddress = new Uri("http://parsing.test/"),
        }, new ParsingGate(4));
        var stopwatch = Stopwatch.StartNew();

        var result = await Handler(http).Handle(new GetCrashReportDiagnosticsQuery(14, Encoding.UTF8.GetBytes(CrashReportParityTests.Fixture("v14.json"))), CancellationToken.None);

        Assert.IsType<ServiceUnavailableException>(result.Error);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), stopwatch.Elapsed.ToString());
    }

    [Fact]
    public async Task Controller_AnswersServiceUnavailable_AsA503ProblemWithRetryAfter()
    {
        var dispatcher = new Mock<IQueryDispatcher>();
        dispatcher
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<CrashReportDiagnosticsModel>>(), It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<Result<CrashReportDiagnosticsModel?>>(new ServiceUnavailableException("Crash report analysis is unavailable right now.", TimeSpan.FromSeconds(30))));

        var httpContext = new DefaultHttpContext();
        var factory = new Mock<ProblemDetailsFactory>();
        factory.Setup(x => x.CreateProblemDetails(It.IsAny<HttpContext>(), It.IsAny<int?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .Returns((HttpContext _, int? status, string? _, string? _, string? detail, string? _) => new ProblemDetails { Status = status, Detail = detail });
        var services = new ServiceCollection();
        services.AddSingleton<IExceptionToProblemDetails>(new ExceptionToProblemDetails(new HttpContextAccessor { HttpContext = httpContext }, factory.Object));
        httpContext.RequestServices = services.BuildServiceProvider();

        foreach (var legacy in new[] { false, true })
        {
            httpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"version\":14}"));
            var controller = new CrashReportsAnalyzerController(dispatcher.Object) { ControllerContext = new ControllerContext { HttpContext = httpContext } };

            var result = legacy
                ? await controller.DiagnosticsLegacy(Microsoft.Extensions.Options.Options.Create(new JsonOptions()), CancellationToken.None)
                : (await controller.Diagnostics(14, CancellationToken.None)).Result;

            var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
            Assert.Equal(StatusCodes.Status503ServiceUnavailable, objectResult.StatusCode);
            Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<ProblemDetails>(objectResult.Value).Status);
            Assert.Equal("30", httpContext.Response.Headers.RetryAfter.ToString());
        }
    }

    [Fact]
    public async Task Controller_KeepsBadRequest_ForAnUnparseableReport()
    {
        var dispatcher = new Mock<IQueryDispatcher>();
        dispatcher
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<CrashReportDiagnosticsModel>>(), It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<Result<CrashReportDiagnosticsModel?>>(new InvalidInputException("Could not parse the submitted crash report content.")));
        var httpContext = new DefaultHttpContext { Request = { Body = new MemoryStream(Encoding.UTF8.GetBytes("x")) } };
        var controller = new CrashReportsAnalyzerController(dispatcher.Object) { ControllerContext = new ControllerContext { HttpContext = httpContext } };

        var result = await controller.Diagnostics(14, CancellationToken.None);

        Assert.Equal(HttpStatusCode.BadRequest, (HttpStatusCode) Assert.IsType<BadRequestObjectResult>(result.Result).StatusCode!);
    }
}
