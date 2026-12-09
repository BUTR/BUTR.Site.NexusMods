namespace BUTR.Site.NexusMods.Application.Quartz.Services;

/// <summary>The Quartz runs executing in this process, by run instance id.</summary>
public interface IQuartzLiveRuns
{
    IReadOnlyCollection<string> RunInstanceIds { get; }
}
