using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RemoveModFromModule;

internal sealed class RemoveModFromModuleCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<RemoveModFromModuleCommand>
{
    public async ValueTask<Result> Handle(RemoveModFromModuleCommand command, CancellationToken ct)
    {
        var provider = command.Provider;
        var providerModId = command.ProviderModId;
        var moduleId = command.ModuleId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await unitOfWrite.RemoveWhereAsync<ModLinkedModuleEntity>(x =>
                x.ModProviderType == provider &&
                x.ModId == providerModId &&
                x.ModuleId == moduleId &&
                x.LinkType == ModToModuleLinkType.ByStaff, ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}