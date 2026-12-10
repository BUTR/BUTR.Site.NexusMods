using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.MergeAccount;

internal sealed class MergeAccountCommandHandler(
    ICurrentUserService userService,
    IAccountMergeTicketStore mergeTicketStore,
    IIntegrationServiceResolver integrationServiceResolver,
    IAccountMergeService accountMergeService) : IAppCommandHandler<MergeAccountCommand>
{
    public async ValueTask<Result> Handle(MergeAccountCommand command, CancellationToken ct)
    {
        // Consumed against the calling account, so a leaked ticket cannot be redeemed by another session, or twice.
        // Spent before the merge runs: a failing merge fails deterministically (same-type integration check), so a
        // retry with the same ticket would fail the same way.
        if (mergeTicketStore.Consume(command.Ticket, userService.UserId) is not { } ticket)
            throw new InvalidInputException("This merge confirmation has expired. Start the link again to retry.");

        // The identity may have been detached or moved since the ticket was issued; absorbing the account would then
        // take everything it owns without gaining the identity that justified the merge, so ownership is re-checked.
        var integration = await integrationServiceResolver.Get(ticket.IntegrationType).GetIntegration(ticket.IntegrationUserId, ct);
        if (integration is null || integration.UserId != ticket.SourceUserId)
            throw new InvalidInputException($"The {ticket.IntegrationType.DisplayName()} account moved since this merge was offered. Start the link again to retry.");

        return await accountMergeService.MergeAsync(ticket.SourceUserId, ticket.TargetUserId, ct);
    }
}