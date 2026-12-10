using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportDiagnostics;

/// <summary>The content is the posted report's UTF-8.</summary>
public sealed record GetCrashReportDiagnosticsQuery(byte Version, ReadOnlyMemory<byte> Content) : IAppQuery<CrashReportDiagnosticsModel>;