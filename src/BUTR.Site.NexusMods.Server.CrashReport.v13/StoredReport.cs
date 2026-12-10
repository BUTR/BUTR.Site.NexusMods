using BUTR.CrashReport.Models;

using System;
using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Server.CrashReport.v13;

/// <summary>
/// The parts of a report that are stored, typed as in <see cref="CrashReportModel"/>. JSON reports are read into this
/// instead: the reader skips the other sections (assemblies, Harmony patches, the enhanced stacktrace and the rest)
/// without building them, and in a real report they are most of its size.
/// </summary>
internal sealed record StoredReport
{
    public required Guid Id { get; set; }
    public required byte Version { get; set; }
    public required ExceptionModel Exception { get; set; }
    public required CrashReportMetadataModel Metadata { get; set; }
    public required IList<ModuleModel> Modules { get; set; } = new List<ModuleModel>();
    public required IList<InvolvedModuleOrPluginModel> InvolvedModules { get; set; } = new List<InvolvedModuleOrPluginModel>();
}
