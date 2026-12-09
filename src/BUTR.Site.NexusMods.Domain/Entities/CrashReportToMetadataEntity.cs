using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportToMetadataEntity : ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required CrashReportId CrashReportId { get; init; }

    public required string? ApplicationName { get; init; }
    public required string? ApplicationVersion { get; init; }

    public required string? LoaderPluginProviderName { get; init; }
    public required string? LoaderPluginProviderVersion { get; init; }

    public required string? LauncherType { get; init; }
    public required string? LauncherVersion { get; init; }

    public required string? Runtime { get; init; }

    public required string? OperatingSystemType { get; init; }
    public required string? OperatingSystemVersion { get; init; }

    public required JsonDocument AdditionalData { get; init; }

    public CrashReportEntity? CrashReport { get; init; }
}