using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

public sealed record ModuleStorageModel
{
    public required ModuleId ModuleId { get; init; }
    public required VersionStorageModel[] Versions { get; init; }
};