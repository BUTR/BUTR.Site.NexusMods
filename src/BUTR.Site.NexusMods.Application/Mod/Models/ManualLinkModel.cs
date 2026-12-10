using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Mod.Models;

public sealed record ManualLinkModel
{
    public required ManualLinkKind Type { get; init; }
    public required string From { get; init; }
    public required string To { get; init; }
    public required string Kind { get; init; }

    public string? Provider { get; init; }
    public required AppUserId? By { get; init; }
    public required Instant? Date { get; init; }

    public string? FromName { get; init; }
    public string? ToName { get; init; }
    public string? ByName { get; init; }
}