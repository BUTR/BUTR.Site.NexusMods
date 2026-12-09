using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsToModulesPaginated;

public sealed record GetModsToModulesByUnverifiedFileExposurePaginatedQuery(
    ModProviderType ModProviderType) : BaseGetModsToModulesPaginatedQuery(ModProviderType, ModToModuleLinkType.ByUnverifiedFileExposure);