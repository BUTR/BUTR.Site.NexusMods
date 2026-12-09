using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModReleases;

public sealed record GetModReleasesQuery(
    ModProviderType ModProviderType,
    ModProviderModId ModId,
    ModuleId? ModuleId) : IAppQuery<List<ModReleaseModel>>;