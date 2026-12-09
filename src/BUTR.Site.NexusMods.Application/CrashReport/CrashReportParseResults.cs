using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Entities.Json;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;

using Microsoft.Extensions.Logging;

using NodaTime;
using NodaTime.Extensions;

using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.CrashReport;

internal enum CrashReportParseOutcome
{
    Parsed,
    ParseFailed,
    UnhandledVersion,
}

/// <summary>
/// Reads a <see cref="CrashReportParseResponse"/> as untrusted input, from the parsing service or the in-process
/// parsers alike, and maps a valid one to the entities that are stored.
/// </summary>
internal static class CrashReportParseResults
{
    // The parsers stop at 64 chained exceptions, which is also System.Text.Json's default nesting limit.
    public const int MaxExceptions = 64;
    public const int MaxModules = 10_000;
    public const int MaxMetadataEntries = 10_000;

    // No field can be longer than the report it was read from; the exception text adds a header per exception.
    public const int MaxTextLength = CrashReportContent.MaxLength;
    public const int MaxExceptionTextLength = CrashReportContent.MaxLength + MaxExceptions * 256;

    // The module as the version's model serializes it escapes every non-ASCII and HTML-sensitive character (6 bytes each).
    public const int MaxManifestLength = 6 * CrashReportContent.MaxLength;

    // The default of JsonDocument, which read the manifest before.
    private static readonly JsonDocumentOptions ManifestJsonOptions = new() { MaxDepth = 64 };

    public static CrashReportParseOutcome ToEntity(
        ILogger logger,
        CrashReportParseResponse response,
        TenantId tenant,
        CrashReportFileId fileId,
        CrashReportUrl url,
        Instant date,
        byte version,
        [NotNullWhen(true)] out CrashReportEntity? crashReport)
    {
        crashReport = null;
        if (Validate(response, version) is { } invalid)
        {
            logger.LogError("Crash report parse answer rejected: {Reason}. FileId: {FileId}, Url: {Url}", invalid, fileId, url);
            return CrashReportParseOutcome.ParseFailed;
        }

        switch (response.Status)
        {
            case CrashReportParseStatus.UnhandledVersion:
                return CrashReportParseOutcome.UnhandledVersion;
            case CrashReportParseStatus.Failed:
                logger.LogError(ParseErrors.ToException(response.Failure!), "Failed to parse crash report. FileId: {FileId}, Url: {Url}", fileId, url);
                return CrashReportParseOutcome.ParseFailed;
        }

        try
        {
            crashReport = Map(response.Report!, tenant, fileId, url, date, version);
            return CrashReportParseOutcome.Parsed;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to map crash report model to entity. FileId: {FileId}, Url: {Url}", fileId, url);
            return CrashReportParseOutcome.ParseFailed;
        }
    }

    /// <summary>Null when the answer is well-formed and within the limits; otherwise why not.</summary>
    internal static string? Validate(CrashReportParseResponse? response, byte version)
    {
        if (response is null)
            return "empty answer";

        switch (response.Status)
        {
            case CrashReportParseStatus.UnhandledVersion:
                return CrashReportReader.IsHandled(version) ? $"version {version} is handled" : null;
            case CrashReportParseStatus.Failed:
                return response.Failure is null ? "failure without details" : null;
            case CrashReportParseStatus.Parsed:
                break;
            default:
                return $"unknown status {(int) response.Status}";
        }

        if (!CrashReportReader.IsHandled(version))
            return $"version {version} is not handled";
        if (response.Report is not { } report)
            return "parsed without a report";
        if (report.Metadata is not { } metadata)
            return "no metadata";
        if (report.Exceptions is not { Count: <= MaxExceptions } exceptions)
            return $"no exception list, or more than {MaxExceptions} exceptions";
        if (report.Modules is not { Count: <= MaxModules } modules)
            return $"no module list, or more than {MaxModules} modules";
        if (!IsText(report.ExceptionText, MaxExceptionTextLength) || report.ExceptionText is null)
            return "missing, overlong or NUL-holding exception text";

        if (!AreTexts(metadata.GameName, metadata.GameVersion, metadata.LoaderPluginProviderName, metadata.LoaderPluginProviderVersion,
                metadata.LauncherType, metadata.LauncherVersion, metadata.Runtime, metadata.OperatingSystemType, metadata.OperatingSystemVersion,
                metadata.ButrLoaderVersion, metadata.BlseVersion, metadata.LauncherExVersion))
            return "overlong or NUL-holding metadata";

        foreach (var exception in exceptions)
        {
            if (exception is null || !AreTexts(exception.Type, exception.SourceModuleId))
                return "empty, overlong or NUL-holding exception";
        }

        for (var i = 0; i < modules.Count; i++)
        {
            if (Validate(modules[i]) is { } invalid)
                return $"module {i}: {invalid}";
        }
        return null;
    }

    private static string? Validate(ParsedCrashReportModuleModel? module)
    {
        if (module is null)
            return "empty entry";
        if (!AreTexts(module.Id, module.Name, module.Version, module.Url) || module.UpdateInfo is { } updateInfo && !AreTexts(updateInfo.Provider, updateInfo.Value))
            return "overlong or NUL-holding text";
        if (module.AdditionalMetadata is not { Count: <= MaxMetadataEntries } entries)
            return $"no metadata list, or more than {MaxMetadataEntries} entries";
        foreach (var entry in entries)
        {
            if (entry is null || !AreTexts(entry.Key, entry.Value))
                return "empty, overlong or NUL-holding metadata entry";
        }
        if (module.InvolvedIndex is < 0)
            return "negative involved index";
        if (module.ManifestUtf8 is not { Length: <= MaxManifestLength } manifest)
            return "missing or overlong manifest";
        if (CrashReportContent.HasJsonNulEscape(manifest))
            return "the manifest holds a NUL character";
        try
        {
            using var document = JsonDocument.Parse(manifest, ManifestJsonOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return "the manifest is not a JSON object";
        }
        catch (JsonException e)
        {
            return $"the manifest is not readable JSON ({e.Message})";
        }
        return null;
    }

    private static bool AreTexts(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!IsText(value, MaxTextLength))
                return false;
        }
        return true;
    }

    // Postgres rejects NUL in text and jsonb.
    private static bool IsText(string? value, int maxLength) => value is null || value.Length <= maxLength && !value.Contains('\0');

    /// <summary>
    /// A stable id for a report that has none, derived from where it is stored so re-ingesting the file yields the same row.
    /// </summary>
    public static Guid LegacyCrashReportId(TenantId tenant, CrashReportFileId fileId)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes($"butr-crash-report:{tenant.Value}:{fileId.Value}"), hash);
        var bytes = hash[..16];
        bytes[6] = (byte) ((bytes[6] & 0x0F) | 0x80); // RFC 9562 version 8 (custom)
        bytes[8] = (byte) ((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }

    private static CrashReportEntity Map(ParsedCrashReportModel report, TenantId tenant, CrashReportFileId fileId, CrashReportUrl url, Instant date, byte version)
    {
        // v13 reports kept their id as uploaded; the HTML and v14 parsers derive one for reports that carry none.
        var id = version != 13 && report.Id == Guid.Empty ? LegacyCrashReportId(tenant, fileId) : report.Id;
        var metadata = report.Metadata;

        var crashReportId = CrashReportId.From(id);
        return CrashReportEntity.Create(new CrashReportDto
        {
            TenantId = tenant,
            Id = crashReportId,
            Url = url,
            Version = CrashReportVersion.From(report.Version),
            GameVersion = GameVersion.From(metadata.GameVersion!),
            Exceptions = report.Exceptions.Select((x, i) =>
            {
                var exceptionTypeId = ExceptionTypeId.From(x.Type!);
                ModuleId? involvedModuleId = x.SourceModuleId != null ? ModuleId.From(x.SourceModuleId) : null;
                return new CrashReportToExceptionTypeEntity
                {
                    TenantId = tenant,
                    CrashReportId = crashReportId,
                    ExceptionTypeId = exceptionTypeId,
                    ExceptionType = ExceptionTypeEntity.Create(tenant, exceptionTypeId),
                    OrderIndex = i,
                    InvolvedModuleId = involvedModuleId,
                    InvolvedModule = involvedModuleId is not null ? ModuleEntity.Create(tenant, involvedModuleId.Value) : null,
                };
            }).ToArray(),
            Exception = report.ExceptionText,
            Metadata = new CrashReportToMetadataEntity
            {
                TenantId = tenant,
                CrashReportId = crashReportId,
                ApplicationName = metadata.GameName,
                ApplicationVersion = metadata.GameVersion,
                LoaderPluginProviderName = metadata.LoaderPluginProviderName,
                LoaderPluginProviderVersion = metadata.LoaderPluginProviderVersion,
                LauncherType = string.IsNullOrEmpty(metadata.LauncherType) ? null : metadata.LauncherType,
                LauncherVersion = string.IsNullOrEmpty(metadata.LauncherVersion) ? null : metadata.LauncherVersion,
                Runtime = string.IsNullOrEmpty(metadata.Runtime) ? null : metadata.Runtime,
                OperatingSystemType = metadata.OperatingSystemType,
                OperatingSystemVersion = metadata.OperatingSystemVersion,
                AdditionalData = JsonSerializer.SerializeToDocument(new Dictionary<string, string?>
                {
                    {"BUTRLoaderVersion", metadata.ButrLoaderVersion},
                    {"BLSEVersion", metadata.BlseVersion},
                    {"LauncherExVersion", metadata.LauncherExVersion},
                }),
            },
            Modules = report.Modules.Select((x, i) =>
            {
                var (modProviderType, modId, listing) = ParseMod(tenant, x.Url);
                var moduleId = ModuleId.From(x.Id!);
                var moduleVersion = ModuleVersion.From(x.Version!);
                var fullManifestBytes = x.ManifestUtf8;
                var manifestHash = ModuleManifestHash.From(Convert.ToHexString(SHA256.HashData(fullManifestBytes)));
                return new CrashReportToModuleEntity
                {
                    TenantId = tenant,
                    CrashReportId = crashReportId,
                    ModuleId = moduleId,
                    Module = ModuleEntity.Create(tenant, moduleId),
                    OrderIndex = i,
                    ModProviderType = modProviderType,
                    ModId = modId,
                    Listing = listing,
                    ModuleVersion = moduleVersion,
                    ManifestHash = manifestHash,
                    Manifest = CrashReportModuleManifestEntity.Create(tenant, manifestHash, moduleId, moduleVersion, JsonSerializer.SerializeToDocument(new ModManifest
                    {
                        ModuleId = moduleId,
                        Name = x.Name!,
                        Version = moduleVersion,
                        Url = x.Url,
                        IsOfficial = x.IsOfficial,
                        IsSingleplayer = x.IsSingleplayer,
                        IsMultiplayer = x.IsMultiplayer,
                        UpdateInfo = x.UpdateInfo is null ? null : new ModUpdateInfo
                        {
                            Provider = x.UpdateInfo.Provider!,
                            Value = x.UpdateInfo.Value!,
                        },
                        AdditionalData = x.AdditionalMetadata.Select(y => new ModManifestMetadataModel
                        {
                            Key = y.Key!,
                            Value = y.Value!,
                        }).ToList(),
                    }), JsonDocument.Parse(fullManifestBytes)),
                    InvolvedIndex = x.InvolvedIndex,
                };
            }).ToList(),
            Files = new List<CrashReportToFileIdEntity>
            {
                new()
                {
                    TenantId = tenant,
                    CrashReportId = crashReportId,
                    FileId = fileId,
                },
            },
            CreatedAt = fileId.Value.Length == 8 ? DateTimeOffset.UnixEpoch.ToInstant() : date,
        });
    }

    private static (ModProviderType? Provider, ModProviderModId? Id, ModListingEntity? Listing) ParseMod(TenantId tenant, string? url)
    {
        if (NexusModsModId.TryParseUrl(url, out var nexus))
            return (ModProviderType.NexusModsMod, nexus, ModListingEntity.CreateUngrouped(tenant, ModProviderType.NexusModsMod, nexus));

        if (SteamWorkshopModId.TryParseUrl(url, out var steam))
            return (ModProviderType.SteamWorkshopItem, steam, ModListingEntity.CreateUngrouped(tenant, ModProviderType.SteamWorkshopItem, steam));

        return (null, null, null);
    }
}
