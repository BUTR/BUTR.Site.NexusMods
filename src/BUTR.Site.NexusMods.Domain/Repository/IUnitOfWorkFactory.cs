using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Repository;

public interface IUnitOfWorkFactory
{
    IUnitOfRead CreateUnitOfRead();
    IUnitOfRead CreateUnitOfRead(TenantId tenant);

    IUnitOfWrite CreateUnitOfWrite();
    IUnitOfWrite CreateUnitOfWrite(TenantId tenant);
}