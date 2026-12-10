using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;

using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroups;

/// <summary>
/// Sets the caller's status and comment on many groups at once, each checked as
/// <see cref="ResolveCrashReportGroup.ResolveCrashReportGroupCommand"/> checks one. A group that cannot be resolved is
/// reported in its own item and does not stop the others.
/// </summary>
public sealed partial record ResolveCrashReportGroupsCommand(
    IReadOnlyList<string> Fingerprints, CrashReportFingerprintStatus Status, string? Comment) : IAppCommand<ResolveCrashReportGroupsResult>
{
    public const int MaxFingerprints = 200;

    public const string NotVisible = "No such fingerprint is visible to you.";
    public const string NotAFingerprint = "Not a fingerprint: a fingerprint is 1 to 32 letters and digits.";

    [GeneratedRegex("^[0-9A-Za-z]{1,32}$")]
    private static partial Regex FingerprintPattern();

    /// <summary>The shape <see cref="ResolveCrashReportGroup.ResolveCrashReportGroupCommandValidator"/> accepts, non-empty.</summary>
    public static bool IsFingerprint(string? value) => value is not null && FingerprintPattern().IsMatch(value);
}

public sealed record ResolveCrashReportGroupsResult(IReadOnlyList<ResolveCrashReportGroupsItem> Items);

/// <param name="Error">Null when the status was set.</param>
public sealed record ResolveCrashReportGroupsItem(string Fingerprint, bool Ok, string? Error);
