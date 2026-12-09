namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record CrashReportEventData(
    Guid CrashReportId,
    string Fingerprint,
    string GameVersion,
    string ExceptionType,
    string Url);