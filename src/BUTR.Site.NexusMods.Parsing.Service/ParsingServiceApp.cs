using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Parsing.NexusMods;
using BUTR.Site.NexusMods.Parsing.SteamWorkshop;
using BUTR.Site.NexusMods.Server.CrashReport.v13;
using BUTR.Site.NexusMods.Server.CrashReport.v14;

using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;

using Polly;
using Polly.Contrib.WaitAndRetry;
using Polly.Extensions.Http;
using Polly.Retry;

using Serilog;
using Serilog.Events;

using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.RateLimiting;

namespace BUTR.Site.NexusMods.Parsing.Service;

/// <summary>
/// Downloads and parses untrusted mod files, and parses untrusted crash reports, for the server. Holds no secrets and has
/// no database: requests carry signed links, a depot grant or the report itself, responses carry what was found.
/// </summary>
public static class ParsingServiceApp
{
    public const string DownloadClientName = "Downloads";

    private const string ParsePolicyName = "parse";
    private const string CrashReportPolicyName = "crash-report";

    // A request is a handful of links or content servers; anything larger is not one.
    public const long MaxRequestBodySize = 256 * 1024;

    // A crash report comes as the UTF-8 bytes the server downloaded or was posted, already capped at the report limit.
    public const long MaxCrashReportBodySize = CrashReportContent.MaxLength;

    public static WebApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = WebApplication.CreateSlimBuilder(args);

        // Built in code: Serilog's configuration reader discovers sinks by reflection, which Native AOT does not keep.
        builder.Services.AddSerilog((sp, configuration) =>
        {
            configuration
                .MinimumLevel.Is(builder.Configuration.GetValue("Serilog:MinimumLevel:Default", LogEventLevel.Information))
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                .Enrich.FromLogContext()
                .WriteTo.Async(x => x.Console())
                .ReadFrom.Services(sp);
        });

        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = MaxRequestBodySize;
        });

        var serviceOptions = builder.Configuration.GetSection(ParsingServiceOptions.SectionName).Get<ParsingServiceOptions>() ?? new ParsingServiceOptions();
        builder.Services.AddSingleton(serviceOptions);
        builder.Services.AddProblemDetails();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(ParsingReaders.Default);

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status503ServiceUnavailable;
            options.AddConcurrencyLimiter(ParsePolicyName, limiter =>
            {
                limiter.PermitLimit = Math.Max(1, serviceOptions.MaxConcurrentRequests);
                limiter.QueueLimit = Math.Max(0, serviceOptions.QueueLimit);
                limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            });
            // Its own slots: the server's analyzer endpoint is public, and neither workload may wait on the other.
            options.AddConcurrencyLimiter(CrashReportPolicyName, limiter =>
            {
                limiter.PermitLimit = Math.Max(1, serviceOptions.MaxConcurrentCrashReportRequests);
                limiter.QueueLimit = Math.Max(0, serviceOptions.CrashReportQueueLimit);
                limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            });
        });

        var assemblyName = Assembly.GetExecutingAssembly().GetName();
        var userAgent = $"{assemblyName.Name ?? "ERROR"} v{assemblyName.Version?.ToString() ?? "ERROR"} (github.com/BUTR)";

        builder.Services.AddTransient<DownloadLoggingHandler>();
        builder.Services.AddHttpClient(DownloadClientName).ConfigureHttpClient((_, client) =>
        {
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
            // Range reads and depot requests carry their own per-request timeouts.
            client.Timeout = Timeout.InfiniteTimeSpan;
        })
            // The default HttpClient logging writes full request URLs, signatures included.
            .RemoveAllLoggers()
            .AddHttpMessageHandler<DownloadLoggingHandler>()
            .AddPolicyHandler(GetRetryPolicy());

        return builder;
    }

    public static WebApplication Configure(WebApplication app)
    {
        app.UseRateLimiter();

        app.MapGet("/health/live", () => Results.Ok());
        app.MapPost("/parse/nexusmods", ParseNexusModsAsync).RequireRateLimiting(ParsePolicyName);
        app.MapPost("/parse/steam-workshop", ParseSteamWorkshopAsync).RequireRateLimiting(ParsePolicyName);
        app.MapPost("/parse/crash-report", ParseCrashReportAsync).RequireRateLimiting(CrashReportPolicyName);

        return app;
    }

    private static Task<IResult> ParseNexusModsAsync(HttpContext context, IHttpClientFactory httpClientFactory, TimeProvider timeProvider, ParsingServiceOptions options, ParsingReaders readers, ILoggerFactory loggerFactory) =>
        HandleAsync(context, options, loggerFactory, ParsingJsonContext.Default.NexusModsParseRequest, static x => x.Validate(),
            static x => $"{x.Format} {x.Source} {DownloadLoggingHandler.Describe(Uri.TryCreate(x.Urls[0], UriKind.Absolute, out var uri) ? uri : null)}",
            (request, ct) => readers.NexusMods(request, httpClientFactory.CreateClient(DownloadClientName), timeProvider, ct));

    private static Task<IResult> ParseSteamWorkshopAsync(HttpContext context, IHttpClientFactory httpClientFactory, TimeProvider timeProvider, ParsingServiceOptions options, ParsingReaders readers, ILoggerFactory loggerFactory) =>
        HandleAsync(context, options, loggerFactory, ParsingJsonContext.Default.SteamWorkshopParseRequest, static x => x.Validate(),
            static x => $"{x.Format} depot {x.DepotId} manifest {x.ManifestId}",
            (request, ct) => readers.SteamWorkshop(request, httpClientFactory.CreateClient(DownloadClientName), timeProvider, ct));

    // The body is the report as UTF-8 and the version comes in the query, so the report is neither escaped into a JSON
    // string nor deserialized from one.
    private static async Task<IResult> ParseCrashReportAsync(HttpContext context, ParsingServiceOptions options, ParsingReaders readers, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger(typeof(ParsingServiceApp));

        if (!byte.TryParse(context.Request.Query["version"], NumberStyles.None, CultureInfo.InvariantCulture, out var version))
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "The 'version' query parameter must be a crash report version (0-255).");

        if (context.Request.ContentLength > MaxCrashReportBodySize)
            return TooLarge();
        // Raised for this endpoint only; every other one keeps the server-wide limit.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeLimit)
            sizeLimit.MaxRequestBodySize = MaxCrashReportBodySize;

        byte[] content;
        try
        {
            content = await ReadCrashReportBodyAsync(context.Request, context.RequestAborted);
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return TooLarge();
        }
        catch (Exception e) when (e is BadHttpRequestException or EndOfStreamException)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "The request body ended before its length.");
        }
        if (content.Length > MaxCrashReportBodySize)
            return TooLarge();

        var started = Stopwatch.GetTimestamp();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(options.CrashReportTimeout);

        CrashReportParseResponse response;
        try
        {
            // CPU-bound: off the request thread, and stopped between its stages once the timeout or the caller ends it.
            response = await Task.Run(() => CrashReportReader.Read(readers.CrashReports, version, content, timeout.Token), timeout.Token);
        }
        catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
        {
            // A report that never finishes in time is the report's failure, so the caller can count it.
            response = CrashReportParseResponse.Failed(new ParseErrorModel
            {
                Kind = ParseErrorKind.Error,
                Type = typeof(TimeoutException).FullName!,
                Message = $"Parsing the report took longer than {options.CrashReportTimeout.TotalSeconds:0} seconds.",
            });
        }

        logger.LogInformation("Parsed crash report v{Version} of {Length} bytes: {Status} in {ElapsedMs:0}ms",
            version, content.Length, response.Status, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        if (response.Failure is { } failure)
            logger.LogDebug("Crash report v{Version} failed: {Type}: {Message}", version, failure.Type, failure.Message);

        return new JsonSequenceResult(ParsingJsonContext.SerializeCrashReportAnswer(response));

        static IResult TooLarge() => Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, detail: $"The report is over {MaxCrashReportBodySize} bytes.");
    }

    // Read once into an array of the declared length; without one, the limit above still bounds the read.
    private static async Task<byte[]> ReadCrashReportBodyAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength is { } length)
        {
            var content = new byte[length];
            await request.Body.ReadExactlyAsync(content, ct);
            return content;
        }

        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    private sealed class JsonSequenceResult(ReadOnlySequence<byte> body) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.ContentType = "application/json";
            httpContext.Response.ContentLength = body.Length;
            foreach (var chunk in body)
                await httpContext.Response.Body.WriteAsync(chunk, httpContext.RequestAborted);
        }
    }

    private static async Task<IResult> HandleAsync<TRequest>(
        HttpContext context, ParsingServiceOptions options, ILoggerFactory loggerFactory, JsonTypeInfo<TRequest> requestType,
        Func<TRequest, string?> validate, Func<TRequest, string> describe, Func<TRequest, CancellationToken, Task<ModParseResponse>> read)
        where TRequest : class
    {
        var logger = loggerFactory.CreateLogger(typeof(ParsingServiceApp));

        TRequest? request;
        try
        {
            request = await JsonSerializer.DeserializeAsync(context.Request.Body, requestType, context.RequestAborted);
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, detail: $"The request body is over {MaxRequestBodySize} bytes.");
        }
        catch (Exception e) when (e is JsonException or BadHttpRequestException or NotSupportedException)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "The request body is not a valid request.");
        }
        if (request is null)
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "The request body is empty.");
        if (validate(request) is { } invalid)
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: invalid);

        var started = Stopwatch.GetTimestamp();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(options.RequestTimeout);

        ModParseResponse response;
        try
        {
            // Range reads block on the network; off the request thread they do not hold up Kestrel's.
            response = await Task.Run(() => read(request, timeout.Token), timeout.Token);
        }
        catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
        {
            // A file that never finishes in time is the file's failure, so the caller can count it, not a service error.
            response = ModParseResponse.Failed(new ParseErrorModel
            {
                Kind = ParseErrorKind.Error,
                Type = typeof(TimeoutException).FullName!,
                Message = $"Reading the file took longer than {options.RequestTimeout.TotalMinutes:0} minutes.",
            });
        }
        catch (Exception e) when (!context.RequestAborted.IsCancellationRequested)
        {
            // A reader bug is the file's failure too, so the caller can count it; a 5xx means the service itself is down.
            logger.LogError(e, "Reading {Request} failed unexpectedly", describe(request));
            response = ModParseResponse.Failed(new ParseErrorModel
            {
                Kind = ParseErrorKind.Error,
                Type = e.GetType().FullName ?? e.GetType().Name,
                Message = e.Message.Length <= ParseErrors.MaxMessageLength ? e.Message : e.Message[..ParseErrors.MaxMessageLength],
            });
        }

        logger.LogInformation("Parsed {Request}: {Status}, {Manifests} manifests, {Errors} entry errors in {ElapsedMs:0}ms",
            describe(request), response.Status, response.Manifests.Count, response.Errors.Count, Stopwatch.GetElapsedTime(started).TotalMilliseconds);

        return Results.Json(response, ParsingJsonContext.Default.ModParseResponse);
    }

    private static AsyncRetryPolicy<HttpResponseMessage> GetRetryPolicy()
    {
        var delay = Backoff.DecorrelatedJitterBackoffV2(medianFirstRetryDelay: TimeSpan.FromSeconds(1), retryCount: 5);
        return Policy<HttpResponseMessage>
            .Handle<HttpRequestException>()
            .OrTransientHttpStatusCode()
            .WaitAndRetryAsync(delay);
    }
}

/// <summary>The readers behind the parse endpoints; replaced only in tests.</summary>
internal sealed record ParsingReaders(
    Func<NexusModsParseRequest, HttpClient, TimeProvider, CancellationToken, Task<ModParseResponse>> NexusMods,
    Func<SteamWorkshopParseRequest, HttpClient, TimeProvider, CancellationToken, Task<ModParseResponse>> SteamWorkshop,
    CrashReportParsers CrashReports)
{
    // The server wires the same parsers for its in-process fallback (Application CrashReportParser.Parsers).
    public static readonly CrashReportParsers CrashReportParsers = new(CrashReportV14.ParseLegacyHtml, CrashReportV13.ParseJson, CrashReportV14.ParseJson);

    public static readonly ParsingReaders Default = new(NexusModsArchiveReader.ReadAsync, SteamDepotReader.ReadAsync, CrashReportParsers);
}

// Settable: the source-generated binder that Native AOT uses skips init-only properties without a warning.
public sealed record ParsingServiceOptions
{
    public const string SectionName = "ParsingService";

    public int MaxConcurrentRequests { get; set; } = 4;

    public int QueueLimit { get; set; } = 16;

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Crash reports parsed at the same time, apart from the mod file slots.</summary>
    public int MaxConcurrentCrashReportRequests { get; set; } = 4;

    public int CrashReportQueueLimit { get; set; } = 8;

    /// <summary>Longest a crash report may parse; past it the report is answered as failed. Under the server's own timeout.</summary>
    public TimeSpan CrashReportTimeout { get; set; } = TimeSpan.FromMinutes(1);
}
