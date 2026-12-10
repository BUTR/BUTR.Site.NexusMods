using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Shared.Commands;

public interface IOAuthLinkCommand : IAppCommand<LinkIntegrationResultModel>
{
    string Code { get; }
    bool Merge { get; }
}