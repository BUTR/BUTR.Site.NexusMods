using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Authentication.Models;

public sealed record UserTypedMetadata
{
    public string? Username { get; init; }
    public string? Email { get; init; }
    public bool EmailConfirmed { get; init; }

    public Dictionary<TenantId, ApplicationRole> Roles { get; init; } = [];
    public ConnectedIntegration[] ConnectedIntegrations { get; init; } = [];
}