using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetFingerprintBreakdown;

/// <summary>The breakdown of one fingerprint group; not found when the caller sees no report of it.</summary>
public sealed record GetFingerprintBreakdownQuery(string Fingerprint) : IAppQuery<FingerprintBreakdownModel>
{
    public const int ListLimit = 20;
    public const int MessageLength = 200;
    public const int CommonModulesSample = 500;
    public const int SampleReports = 5;
    public const int Weeks = 12;
}
