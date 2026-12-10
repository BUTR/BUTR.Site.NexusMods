using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.GitHub.Commands.SweepWebhookEvents;
using BUTR.Site.NexusMods.Domain.Entities;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.GitHub;

public sealed class GitHubMergedPullRequestResolutionTests
{
    private static readonly Instant MergedAt = Instant.FromUtc(2026, 12, 1, 10, 0);

    [Fact]
    public void IsUpdatedSince_FalseWhenNoRow()
    {
        Assert.False(CrashReportGroupResolution.IsUpdatedSince(null, MergedAt));
    }

    [Fact]
    public void IsUpdatedSince_FalseForRowWrittenBeforeMerge()
    {
        Assert.False(CrashReportGroupResolution.IsUpdatedSince(MergedAt - Duration.FromMinutes(1), MergedAt));
    }

    [Fact]
    public void IsUpdatedSince_TrueForRowWrittenAfterMerge()
    {
        Assert.True(CrashReportGroupResolution.IsUpdatedSince(MergedAt + Duration.FromHours(1), MergedAt));
    }

    private static GitHubWebhookEventEntity CreateEvent() =>
        GitHubWebhookEventEntity.Create(Guid.NewGuid(), 42, "owner/repo", 7, "fixes fp:abc", null, MergedAt, MergedAt);

    [Fact]
    public void IsSweepable_TrueForPendingEvent()
    {
        var isSweepable = SweepGitHubWebhookEventsCommandHandler.IsSweepable.Compile();

        Assert.True(isSweepable(CreateEvent()));
    }

    [Fact]
    public void IsSweepable_FalseForProcessedEvent()
    {
        var isSweepable = SweepGitHubWebhookEventsCommandHandler.IsSweepable.Compile();
        var entity = CreateEvent();
        entity.MarkProcessed(MergedAt);

        Assert.False(isSweepable(entity));
    }

    [Fact]
    public void IsSweepable_StopsAfterMaxAttempts()
    {
        var isSweepable = SweepGitHubWebhookEventsCommandHandler.IsSweepable.Compile();
        var entity = CreateEvent();

        for (var i = 0; i < GitHubWebhookEventEntity.MaxAttempts - 1; i++)
            entity.MarkFailed("boom", MergedAt);
        Assert.True(isSweepable(entity));

        entity.MarkFailed("boom", MergedAt);
        Assert.False(isSweepable(entity));
    }
}
