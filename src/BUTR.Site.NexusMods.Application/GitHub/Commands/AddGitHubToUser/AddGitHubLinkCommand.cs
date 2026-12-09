using BUTR.Site.NexusMods.Application.Shared.Commands;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.AddGitHubToUser;

public sealed record AddGitHubLinkCommand(
    string Code,
    bool Merge = false) : IOAuthLinkCommand;