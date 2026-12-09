using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Authentication.Models;

public sealed record ConnectedIntegration
{
    public required IntegrationType Type { get; init; }
    public required string? Id { get; init; }
    public required TenantId[] Owned { get; init; }
}