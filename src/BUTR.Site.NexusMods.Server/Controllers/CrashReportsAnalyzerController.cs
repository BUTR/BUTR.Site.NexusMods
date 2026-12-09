using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportDiagnostics;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Server.RateLimiting;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils.Routing;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]/[action]"), AllowAnonymous, TenantRequired]
[EnableRateLimiting(RateLimitPolicies.CrashReportDiagnostics), RequestSizeLimit(CrashReportLimits.MaxContentLength)]
public sealed class CrashReportsAnalyzerController(IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    private const string TooLarge = "The crash report is larger than 8 MiB.";

    private static JsonSerializerOptions? _legacyJsonOptions;

    [HttpPost]
    [ProducesResponseType<CrashReportDiagnosticsModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<CrashReportDiagnosticsModel?>> Diagnostics(
        [FromQuery, Required, BindRequired] byte version, CancellationToken ct)
    {
        if (version == 0)
            return BadRequest("The 'version' query parameter must be a crash report version.");

        if (await ReadBodyAsync(ct) is not { } content)
            return StatusCode(StatusCodes.Status413PayloadTooLarge, TooLarge);

        var result = await queryDispatcher.QueryAsync(new GetCrashReportDiagnosticsQuery(version, content), ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }

    // Request shape of released clients: the crash report JSON model as the body, without the 'version' query.
    [HttpPost("~/api/v1/crash-reports-analyzer/diagnostics"), ApiExplorerSettings(IgnoreApi = true), QueryParameterAbsent("version")]
    public async Task<IActionResult> DiagnosticsLegacy([FromServices] IOptions<JsonOptions> jsonOptions, CancellationToken ct)
    {
        if (await ReadBodyAsync(ct) is not { } content)
            return StatusCode(StatusCodes.Status413PayloadTooLarge, TooLarge);
        if (!TryGetLegacyVersion(content.Span, out var version))
            return BadRequest("The body must be a crash report JSON model with a 'version' of 13 or later.");

        var result = await queryDispatcher.QueryAsync(new GetCrashReportDiagnosticsQuery(version, content), ct);
        if (!result.IsSuccess)
            return Failure(result.Error);

        _legacyJsonOptions ??= CreateLegacyJsonOptions(jsonOptions.Value.JsonSerializerOptions);
        return new JsonResult(result.Value, _legacyJsonOptions);
    }

    // The parsing service being down or busy is a 503 problem with Retry-After; anything else is the report's fault.
    private ObjectResult Failure(DomainException error)
    {
        if (error is not ServiceUnavailableException)
            return BadRequest(error.Message);

        var problemDetails = HttpContext.RequestServices.GetRequiredService<IExceptionToProblemDetails>().Convert(error);
        return new ObjectResult(problemDetails) { StatusCode = problemDetails.Status };
    }

    // Null when the body is over the RequestSizeLimit. Kept as UTF-8, without a byte order mark and with invalid sequences
    // replaced, as reading it as text did.
    private async Task<ReadOnlyMemory<byte>?> ReadBodyAsync(CancellationToken ct)
    {
        try
        {
            using var buffer = new MemoryStream((int) (Request.ContentLength ?? 0));
            await Request.Body.CopyToAsync(buffer, ct);
            ReadOnlyMemory<byte> content = buffer.GetBuffer().AsMemory(0, (int) buffer.Length);
            if (content.Span.StartsWith(Encoding.UTF8.Preamble))
                content = content[Encoding.UTF8.Preamble.Length..];
            return CrashReportContent.ToValidUtf8(content);
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return null;
        }
    }

    // Released clients posted v13 or v14 models; the old server read every body with the v14 model.
    internal static bool TryGetLegacyVersion(ReadOnlySpan<byte> content, out byte version)
    {
        version = 0;
        try
        {
            var reader = new Utf8JsonReader(content, new JsonReaderOptions { MaxDepth = 1024 });
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                return false;

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var isVersion = string.Equals(reader.GetString(), "version", StringComparison.OrdinalIgnoreCase);
                reader.Read();
                if (!isVersion)
                {
                    reader.Skip();
                    continue;
                }

                if (reader.TokenType != JsonTokenType.Number || !reader.TryGetByte(out var value) || value < 13)
                    return false;

                version = value == 13 ? (byte) 13 : (byte) 14;
                return true;
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    // Released clients received enum values in camelCase.
    internal static JsonSerializerOptions CreateLegacyJsonOptions(JsonSerializerOptions source)
    {
        var options = new JsonSerializerOptions(source);
        for (var i = options.Converters.Count - 1; i >= 0; i--)
        {
            if (options.Converters[i] is JsonStringEnumConverter)
                options.Converters.RemoveAt(i);
        }
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
