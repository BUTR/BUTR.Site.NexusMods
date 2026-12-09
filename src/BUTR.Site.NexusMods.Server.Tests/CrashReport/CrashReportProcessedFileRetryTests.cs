using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportProcessedFileRetryTests
{
    private static readonly Instant LastAttempt = Instant.FromUtc(2026, 1, 1, 0, 0);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(7, 64)]
    public void FailedFileIsRetriedAfterDoublingDelay(int attemptCount, int delayHours)
    {
        var due = LastAttempt + Duration.FromHours(delayHours);

        Assert.False(CrashReportProcessedFileEntity.IsRetryDue(CrashReportFileProcessStatus.Failed, attemptCount, LastAttempt, due - Duration.FromMinutes(1)));
        Assert.True(CrashReportProcessedFileEntity.IsRetryDue(CrashReportFileProcessStatus.Failed, attemptCount, LastAttempt, due));
    }

    [Fact]
    public void FailedFileStopsRetryingAtMaxAttempts()
    {
        var muchLater = LastAttempt + Duration.FromDays(365);

        Assert.False(CrashReportProcessedFileEntity.IsRetryDue(CrashReportFileProcessStatus.Failed, CrashReportProcessedFileEntity.MaxFailedAttempts, LastAttempt, muchLater));
    }

    [Fact]
    public void NonFailedFileIsNeverRetried()
    {
        var muchLater = LastAttempt + Duration.FromDays(365);

        Assert.False(CrashReportProcessedFileEntity.IsRetryDue(CrashReportFileProcessStatus.Ignored, 1, LastAttempt, muchLater));
        Assert.False(CrashReportProcessedFileEntity.IsRetryDue(CrashReportFileProcessStatus.UnhandledVersion, 1, LastAttempt, muchLater));
    }
}
