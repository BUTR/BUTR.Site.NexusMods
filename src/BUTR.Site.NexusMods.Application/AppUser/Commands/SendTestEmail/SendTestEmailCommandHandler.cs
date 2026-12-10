using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.SendTestEmail;

internal sealed class SendTestEmailCommandHandler(
    IEmailSender emailSender) : IAppCommandHandler<SendTestEmailCommand>
{
    public async ValueTask<Result> Handle(SendTestEmailCommand command, CancellationToken ct)
    {
        await emailSender.SendTestEmailAsync(command.Email.Trim(), ct);
        return Result.Success();
    }
}