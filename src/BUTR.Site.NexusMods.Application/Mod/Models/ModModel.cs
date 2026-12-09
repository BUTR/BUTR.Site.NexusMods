using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record ModModel
{
    public required string Key { get; init; } // display key "M-####"
    public required ModId ModId { get; init; }
    public required string Name { get; init; }
    public required ModSourceModel[] Sources { get; init; }
    public required ModModuleModel[] Modules { get; init; }
    public required string[] SharedWith { get; init; }
    public required int Reports { get; init; } // last 30 days
}

public sealed record ModSourceModel
{
    public required ModProviderType Provider { get; init; }
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required ModListingLinkType LinkType { get; init; }
}

public sealed record ModModuleModel
{
    public required string Id { get; init; }
    public required ModuleLinkProvenance Prov { get; init; }
    public required ModProviderType[] Providers { get; init; }
}