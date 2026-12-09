namespace BUTR.Site.NexusMods.Application.Eventing;

public static class KnownEventTypes
{
    public const string CrashReportCreated = "crash_report.created";
    public const string CrashReportFingerprintNew = "crash_report.fingerprint.new";

    public static readonly IReadOnlyList<string> All = [CrashReportCreated, CrashReportFingerprintNew];

    public static bool IsKnown(string type) => type is CrashReportCreated or CrashReportFingerprintNew;
}