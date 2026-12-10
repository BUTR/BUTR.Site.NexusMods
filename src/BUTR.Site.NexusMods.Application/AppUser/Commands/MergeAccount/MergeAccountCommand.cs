using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.MergeAccount;

/// <summary>
/// Completes an account merge the caller was offered a ticket for. The ticket is the authorization: it is
/// issued only after this session proved it controls the login identity of the account being absorbed.
/// </summary>
public sealed record MergeAccountCommand(
    string Ticket) : IAppCommand;