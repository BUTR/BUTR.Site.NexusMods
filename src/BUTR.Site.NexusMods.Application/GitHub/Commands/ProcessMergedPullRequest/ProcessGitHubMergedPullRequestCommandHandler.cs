using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.GitHub.Services;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.ProcessMergedPullRequest;

internal sealed class ProcessGitHubMergedPullRequestCommandHandler(
    IGitHubMergedPullRequestProcessor processor) : IAppCommandHandler<ProcessGitHubMergedPullRequestCommand, int>
{
    public async ValueTask<Result<int>> Handle(ProcessGitHubMergedPullRequestCommand command, CancellationToken ct)
    {
        return await processor.ProcessAsync(
            command.RepositoryId, command.RepositoryFullName, command.PullRequestNumber,
            command.Title, command.Body, command.MergedAt, ct);
    }
}