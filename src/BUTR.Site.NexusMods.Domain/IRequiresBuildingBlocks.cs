namespace BUTR.Site.NexusMods.Domain;

/// <summary>
/// Receives the building-block rows an entity's foreign keys point at.
/// </summary>
public interface IBuildingBlockCollector
{
    void Require<TEntity>(TEntity buildingBlock) where TEntity : class, IEntity;
}

/// <summary>
/// Implemented by entities whose foreign keys reference building-block rows
/// (<see cref="Entities.ModuleEntity"/>, <see cref="Entities.ModEntity"/>, ...).
/// Persistence provisions the declared rows (insert-or-ignore) before the entity
/// itself is written, so use cases never have to ensure they exist.
/// </summary>
public interface IRequiresBuildingBlocks
{
    void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector);
}