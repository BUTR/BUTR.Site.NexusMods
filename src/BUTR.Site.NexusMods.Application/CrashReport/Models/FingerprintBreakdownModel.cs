using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

/// <summary>What varies between the reports of one fingerprint group and what does not, over all time.</summary>
public sealed record FingerprintBreakdownModel
{
    public required string Fingerprint { get; init; }
    public required int Count { get; init; }
    public required Instant FirstSeen { get; init; }
    public required Instant LastSeen { get; init; }

    /// <summary>The last 12 weeks ending now, oldest first, empty weeks included.</summary>
    public required WeekCountModel[] ReportsPerWeek { get; init; }

    public required BreakdownListModel<CountedValueModel> GameVersions { get; init; }
    public required BreakdownListModel<InvolvedModuleBreakdownModel> InvolvedModules { get; init; }
    public required CommonModulesModel CommonModules { get; init; }

    /// <summary>Innermost exception messages, cut to 200 characters. Messages are in the player's language.</summary>
    public required BreakdownListModel<CountedValueModel> ExceptionMessages { get; init; }

    public required SampleReportModel[] SampleReports { get; init; }
}

/// <summary>At most 20 entries, most frequent first; <see cref="Omitted"/> counts the entries left out.</summary>
public sealed record BreakdownListModel<T>
{
    public required T[] Items { get; init; }
    public required int Omitted { get; init; }
}

public sealed record WeekCountModel
{
    public required Instant WeekStart { get; init; }
    public required int Count { get; init; }
}

public sealed record CountedValueModel
{
    public required string Value { get; init; }
    public required int Count { get; init; }
}

public sealed record InvolvedModuleBreakdownModel
{
    public required string ModuleId { get; init; }
    public required int Count { get; init; }
    public required BreakdownListModel<ModuleVersionBreakdownModel> Versions { get; init; }
}

public sealed record ModuleVersionBreakdownModel
{
    /// <summary>Null when the reports did not record a version.</summary>
    public required string? Version { get; init; }
    public required int Count { get; init; }
    public required Instant FirstSeen { get; init; }
    public required Instant LastSeen { get; init; }
}

/// <summary>
/// Non-official modules loaded in every one of the newest <see cref="BasedOnReports"/> reports, whether or not they are
/// on the stack. <see cref="BasedOnReports"/> is below the group's count when the group was sampled.
/// </summary>
public sealed record CommonModulesModel
{
    public required int BasedOnReports { get; init; }
    public required BreakdownListModel<string> Modules { get; init; }
}

public sealed record SampleReportModel
{
    public required string Id { get; init; }
    public required string Url { get; init; }
}
