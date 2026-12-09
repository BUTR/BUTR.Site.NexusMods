using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.SendTestEmail;

public sealed record SendTestEmailCommand(
    string Email) : IAppCommand;