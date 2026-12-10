using BUTR.Site.NexusMods.Application.Mod;

using NodaTime;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

// The listing gate: a mod (or one of its mod files) is fetched only when a listing could still turn up work.
public sealed class ModProcessingGateTests
{
    private static readonly Instant T0 = Instant.FromUtc(2026, 8, 26, 12, 0);

    [Fact]
    public void NeverProcessed_MustFetch() =>
        Assert.True(ModProcessing.MayHaveUnprocessedFiles(latestUpload: T0, lastProcessedAt: null, hasPending: false));

    [Fact]
    public void UnknownLatestUpload_MustFetch() =>
        Assert.True(ModProcessing.MayHaveUnprocessedFiles(latestUpload: null, lastProcessedAt: T0, hasPending: false));

    [Fact]
    public void PendingRetryOrDeferral_MustFetch_EvenWithNothingNew() =>
        Assert.True(ModProcessing.MayHaveUnprocessedFiles(latestUpload: T0 - Duration.FromDays(10), lastProcessedAt: T0, hasPending: true));

    [Fact]
    public void UploadNewerThanLastPass_MustFetch() =>
        Assert.True(ModProcessing.MayHaveUnprocessedFiles(latestUpload: T0 + Duration.FromMinutes(1), lastProcessedAt: T0, hasPending: false));

    [Fact]
    public void UploadJustBeforeLastPass_StillFetches_WithinSlack() =>
        // Provider timestamps and the local clock differ; an upload 30 minutes before the pass may not be listable yet.
        Assert.True(ModProcessing.MayHaveUnprocessedFiles(latestUpload: T0 - Duration.FromMinutes(30), lastProcessedAt: T0, hasPending: false));

    [Fact]
    public void NoRecentUpload_ProcessedBefore_NothingPending_Skips() =>
        Assert.False(ModProcessing.MayHaveUnprocessedFiles(ModProcessing.NoRecentUpload, lastProcessedAt: T0 - Duration.FromDays(300), hasPending: false));

    [Fact]
    public void NoRecentUpload_NeverProcessed_MustFetch() =>
        Assert.True(ModProcessing.MayHaveUnprocessedFiles(ModProcessing.NoRecentUpload, lastProcessedAt: null, hasPending: false));

    [Fact]
    public void UploadWellBeforeLastPass_NothingPending_Skips() =>
        Assert.False(ModProcessing.MayHaveUnprocessedFiles(latestUpload: T0 - Duration.FromHours(2), lastProcessedAt: T0, hasPending: false));
}