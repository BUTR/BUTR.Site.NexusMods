using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.ConfirmEmail;

public sealed record ConfirmEmailCommand(
    string Token) : IAppCommand;