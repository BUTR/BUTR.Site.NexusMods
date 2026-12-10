using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record AccountMergeConflictModel
{
    public required IntegrationType[] Integrations { get; init; }

    public required int LinkedListingCount { get; init; }

    public required int StaffModGrantCount { get; init; }

    public required int ModuleGrantCount { get; init; }

    public int ApiKeyCount { get; init; }

    public int WebhookSubscriptionCount { get; init; }

    public required string[] Roles { get; init; }

    public required bool CanMerge { get; init; }

    /// <summary>
    /// Single-use authorization to proceed with this merge, valid for a few minutes. Set only when
    /// <see cref="CanMerge"/> is true; it carries the identity verification forward so confirming does not
    /// require a second provider round-trip. See <see cref="Services.IAccountMergeTicketStore"/>.
    /// </summary>
    public string? MergeTicket { get; init; }
}

public sealed record LinkIntegrationResultModel
{
    public required bool Linked { get; init; }

    public AccountMergeConflictModel? Conflict { get; init; }

    public static LinkIntegrationResultModel Success() => new() { Linked = true };
    public static LinkIntegrationResultModel MergeRequired(AccountMergeConflictModel conflict) => new() { Linked = false, Conflict = conflict };
}