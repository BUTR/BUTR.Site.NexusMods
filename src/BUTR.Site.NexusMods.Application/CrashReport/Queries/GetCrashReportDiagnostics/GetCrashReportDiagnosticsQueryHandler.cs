using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NodaTime.Extensions;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportDiagnostics;

internal sealed class GetCrashReportDiagnosticsQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    IServiceProvider serviceProvider,
    IParsingClient parsingClient,
    ILogger<GetCrashReportDiagnosticsQueryHandler> logger,
    TimeProvider timeProvider) : IAppQueryHandler<GetCrashReportDiagnosticsQuery, CrashReportDiagnosticsModel?>
{
    // Long enough for the service to restart, or for a busy slot to free up.
    internal static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(30);

    // A blank body is answered without the parsing service.
    private static ReadOnlySpan<byte> Whitespace => " \t\r\n\f\v"u8;

    public async ValueTask<Result<CrashReportDiagnosticsModel?>> Handle(GetCrashReportDiagnosticsQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        var diagnosticService = serviceProvider.GetKeyedService<ICrashReportDiagnosticService>(tenant);
        if (diagnosticService is null)
            return new CrashReportDiagnosticsModel { Suggestions = [], ModuleSuggestions = [], ModuleUpdates = [] };

        if (query.Content.Span.IndexOfAnyExcept(Whitespace) < 0)
            return new InvalidInputException("Could not parse the submitted crash report content.");

        CrashReportParseResponse response;
        try
        {
            response = await parsingClient.ParseCrashReportAsync(query.Version, query.Content, CrashReportParseOrigin.Diagnostics, ct);
        }
        catch (Exception e) when (e is ParsingUnavailableException or ParsingInterruptedException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Crash report diagnostics could not reach the parsing service");
            return new ServiceUnavailableException("Crash report analysis is unavailable right now. Try again later.", RetryAfter);
        }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException)
        {
            logger.LogWarning(e, "The parsing service did not parse a submitted crash report");
            return new InvalidInputException("Could not parse the submitted crash report content.");
        }

        var fileId = CrashReportFileId.From("diagnostics");
        var url = CrashReportUrl.From(string.Empty);
        var date = timeProvider.GetUtcNow().ToInstant();
        if (CrashReportParseResults.ToEntity(logger, response, tenant, fileId, url, date, query.Version, out var crashReport) != CrashReportParseOutcome.Parsed || crashReport is null)
            return new InvalidInputException("Could not parse the submitted crash report content.");

        var moduleSuggestions = diagnosticService.GetModuleSuggestions(crashReport).ToList();
        return new CrashReportDiagnosticsModel
        {
            Suggestions = [],
            ModuleSuggestions = moduleSuggestions,
            ModuleUpdates = [],
        };
    }
}
