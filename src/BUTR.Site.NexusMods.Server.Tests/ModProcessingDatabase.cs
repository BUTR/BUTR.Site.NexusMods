using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Moq;

using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Server.Tests;

// The unit-of-work factory the mod processing helpers see: reads come from the lists, processed-file writes are captured.
internal sealed class ModProcessingDatabase
{
    public readonly List<ModProcessedFileEntity> Processed = new();
    public readonly List<ModToReleaseEntity> Releases = new();
    public readonly List<ModLinkedModuleEntity> Exposures = new();
    public readonly List<ModProcessedFileEntity> Recorded = new();
    public readonly List<string> Locks = new();
    public int Transactions;

    public IUnitOfWorkFactory Factory()
    {
        var factory = new Mock<IUnitOfWorkFactory>();
        factory.Setup(x => x.CreateUnitOfRead()).Returns(() => UnitOfRead());
        factory.Setup(x => x.CreateUnitOfRead(It.IsAny<TenantId>())).Returns(() => UnitOfRead());
        factory.Setup(x => x.CreateUnitOfWrite()).Returns(() => UnitOfWrite());
        factory.Setup(x => x.CreateUnitOfWrite(It.IsAny<TenantId>())).Returns(() => UnitOfWrite());
        return factory.Object;
    }

    private IUnitOfRead UnitOfRead()
    {
        var unitOfRead = new Mock<IUnitOfRead>();
        unitOfRead.Setup(x => x.Query<ModProcessedFileEntity>()).Returns(() => new AsyncQueryable<ModProcessedFileEntity>(Processed.ToList()));
        unitOfRead.Setup(x => x.Query<ModToReleaseEntity>()).Returns(() => new AsyncQueryable<ModToReleaseEntity>(Releases.ToList()));
        return unitOfRead.Object;
    }

    private IUnitOfWrite UnitOfWrite()
    {
        var unitOfWrite = new Mock<IUnitOfWrite>();
        unitOfWrite.Setup(x => x.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> operation, CancellationToken ct) =>
            {
                Transactions++;
                return operation(ct);
            });
        unitOfWrite.Setup(x => x.LockForTransactionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((string key, CancellationToken _) => Locks.Add(key))
            .Returns(Task.CompletedTask);
        unitOfWrite.Setup(x => x.Query<ModProcessedFileEntity>()).Returns(() => new AsyncQueryable<ModProcessedFileEntity>(Processed.ToList()));
        unitOfWrite.Setup(x => x.Query<ModLinkedModuleEntity>()).Returns(() => new AsyncQueryable<ModLinkedModuleEntity>(Exposures.ToList()));
        unitOfWrite.Setup(x => x.Query<ModProviderUserEntity>()).Returns(() => new AsyncQueryable<ModProviderUserEntity>(Array.Empty<ModProviderUserEntity>()));
        unitOfWrite.Setup(x => x.Query<ModListingEntity>()).Returns(() => new AsyncQueryable<ModListingEntity>(Array.Empty<ModListingEntity>()));
        unitOfWrite.Setup(x => x.AddOrUpdateAsync(It.IsAny<ModProcessedFileEntity>(), It.IsAny<Expression<Func<ModProcessedFileEntity, ModProcessedFileEntity, ModProcessedFileEntity>>>(), It.IsAny<CancellationToken>()))
            .Callback((ModProcessedFileEntity entity, Expression<Func<ModProcessedFileEntity, ModProcessedFileEntity, ModProcessedFileEntity>> _, CancellationToken _) => Recorded.Add(entity))
            .Returns(Task.CompletedTask);
        return unitOfWrite.Object;
    }
}
