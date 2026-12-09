using BUTR.CrashReport.Bannerlord.Parser;
using BUTR.CrashReport.Models;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Server.CrashReport.v14.Extensions;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;

namespace BUTR.Site.NexusMods.Server.CrashReport.v14;

/// <summary>
/// Reads untrusted v14 JSON and legacy HTML reports with this assembly's own copy of BUTR.CrashReport and returns plain data.
/// Runs in the parsing service, or in the server when none is configured; it references no Domain type.
/// </summary>
public static class CrashReportV14
{
    // JSON reports cannot nest deeper than System.Text.Json's default MaxDepth (64) either.
    public const int MaxExceptionChainLength = 64;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        TypeInfoResolver = new RelaxRequiredResolver(SerializerContext.Default),
    };

    private static IEnumerable<ExceptionModel> FromException(ExceptionModel exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            yield return current;
        }
    }

    private static int ExceptionChainLength(ExceptionModel? exception)
    {
        var length = 0;
        for (var current = exception; current is not null && length <= MaxExceptionChainLength; current = current.InnerException)
            length++;
        return length;
    }

    private static string GetException(ExceptionModel? exception)
    {
        var text = new TextParts();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            text.Append($"""

{(current == exception ? string.Empty : "Inner ")}Exception information
Type: {current.Type}
Message: {current.Message}
CallStack:
{current.CallStack}


""");
        }
        return text.ToString();
    }

    private static readonly JsonTypeInfo<StoredReport> ReportType = (JsonTypeInfo<StoredReport>) JsonOptions.GetTypeInfo(typeof(StoredReport));

    /// <summary>Parses an untrusted legacy HTML report (version 12 and older) into plain data; whatever goes wrong is the report's failure.</summary>
    public static CrashReportParseResponse ParseLegacyHtml(byte version, ReadOnlyMemory<byte> utf8, CancellationToken ct) =>
        ParseLegacyHtml(version, utf8, storedPartsOnly: true, ct);

    internal static CrashReportParseResponse ParseLegacyHtml(byte version, ReadOnlyMemory<byte> utf8, bool storedPartsOnly, CancellationToken ct)
    {
        var content = LegacyHtmlExceptionMarkup.EscapeGenerics(LegacyHtmlDynamicAssemblies.MarkUnhashed(Encoding.UTF8.GetString(utf8.Span)));

        // The stored part alone, where it can be told apart safely; otherwise the whole report.
        if (storedPartsOnly && LegacyHtmlStoredParts.Read(content, ct) is { } head)
            content = head;
        else if (LegacyHtmlGuard.Check(content, ct) is { } rejection)
            return CrashReportParseResponse.Failed($"Rejected before parsing: {rejection}");

        CrashReportModel? report;
        try
        {
            ct.ThrowIfCancellationRequested();
            report = CrashReportParser.ParseLegacyHtml(version, content);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            return CrashReportParseResponse.Failed(ParseErrors.From(e));
        }

        if (report is null)
            return CrashReportParseResponse.Failed("The parser returned no report.");

        for (var current = report.Exception; current is not null; current = current.InnerException)
        {
            current.Type = LegacyHtmlExceptionText.Clean(current.Type);
            current.Message = LegacyHtmlExceptionText.Clean(current.Message);
            current.CallStack = LegacyHtmlExceptionText.Clean(current.CallStack);
        }

        return FromModel(new StoredReport
        {
            Id = report.Id,
            Version = report.Version,
            Exception = report.Exception,
            Metadata = report.Metadata,
            Modules = report.Modules,
            InvolvedModules = report.InvolvedModules,
        }, ct);
    }

    /// <summary>Parses an untrusted v14 JSON report into plain data; whatever goes wrong is the report's failure.</summary>
    public static CrashReportParseResponse ParseJson(byte version, ReadOnlyMemory<byte> utf8, CancellationToken ct)
    {
        if (version != 14)
            return CrashReportParseResponse.Failed($"Version {version} is not a v14 report.");

        StoredReport? report;
        try
        {
            ct.ThrowIfCancellationRequested();
            report = JsonSerializer.Deserialize(utf8.Span, ReportType);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            return CrashReportParseResponse.Failed(ParseErrors.From(e));
        }

        return report is null
            ? CrashReportParseResponse.Failed("The report is JSON null.")
            : FromModel(report, ct);
    }

    private static CrashReportParseResponse FromModel(StoredReport report, CancellationToken ct)
    {
        if (ExceptionChainLength(report.Exception) > MaxExceptionChainLength)
            return CrashReportParseResponse.Failed($"The report has more than {MaxExceptionChainLength} chained exceptions.");

        try
        {
            var butrLoaderVersion = report.Metadata.AdditionalMetadata.FirstOrDefault(x => x.Key == "BUTRLoaderVersion")?.Value;
            var blseVersion = report.Metadata.AdditionalMetadata.FirstOrDefault(x => x.Key == "BLSEVersion")?.Value;
            var launcherExVersion = report.Metadata.AdditionalMetadata.FirstOrDefault(x => x.Key == "LauncherExVersion")?.Value;

            return CrashReportParseResponse.Parsed(new ParsedCrashReportModel
            {
                Id = report.Id,
                Version = report.Version,
                Exceptions = FromException(report.Exception).Select(x => new ParsedCrashReportExceptionModel
                {
                    Type = x.Type,
                    SourceModuleId = x.SourceModuleId,
                }).ToArray(),
                ExceptionText = GetException(report.Exception),
                Metadata = new ParsedCrashReportMetadataModel
                {
                    GameName = report.Metadata.GameName,
                    GameVersion = report.Metadata.GameVersion,
                    LoaderPluginProviderName = report.Metadata.LoaderPluginProviderName,
                    LoaderPluginProviderVersion = report.Metadata.LoaderPluginProviderVersion,
                    LauncherType = report.Metadata.LauncherType,
                    LauncherVersion = report.Metadata.LauncherVersion,
                    Runtime = report.Metadata.Runtime,
                    OperatingSystemType = report.Metadata.OperatingSystemType.ToString(),
                    OperatingSystemVersion = report.Metadata.OperatingSystemVersion,
                    ButrLoaderVersion = butrLoaderVersion,
                    BlseVersion = blseVersion,
                    LauncherExVersion = launcherExVersion,
                },
                Modules = report.Modules.DistinctBy(x => new { x.Id }).Select(x =>
                {
                    ct.ThrowIfCancellationRequested();
                    var involvedIndex = report.InvolvedModules.IndexOf(y => y.ModuleOrLoaderPluginId == x.Id);
                    return new ParsedCrashReportModuleModel
                    {
                        Id = x.Id,
                        Name = x.Name,
                        Version = x.Version,
                        Url = x.Url,
                        IsOfficial = x.IsOfficial,
                        IsSingleplayer = x.IsSingleplayer,
                        IsMultiplayer = x.IsMultiplayer,
                        UpdateInfo = x.UpdateInfo is null ? null : new ParsedCrashReportUpdateInfoModel
                        {
                            Provider = x.UpdateInfo.Provider,
                            Value = x.UpdateInfo.Value,
                        },
                        AdditionalMetadata = x.AdditionalMetadata.Where(y => y.Value != null!).Select(y => new ParsedCrashReportMetadataEntryModel
                        {
                            Key = y.Key,
                            Value = y.Value,
                        }).ToArray(),
                        InvolvedIndex = involvedIndex == -1 ? null : involvedIndex,
                        ManifestUtf8 = JsonSerializer.SerializeToUtf8Bytes(x, SerializerContext.Default.ModuleModel),
                    };
                }).ToArray(),
            });
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            return CrashReportParseResponse.Failed(ParseErrors.From(e));
        }
    }
}
