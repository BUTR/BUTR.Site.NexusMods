using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddModToModule;

internal sealed class AddModToModuleCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<AddModToModuleCommand>
{
    public async ValueTask<Result> Handle(AddModToModuleCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var provider = command.Provider;
        var providerModId = command.ProviderModId;
        var moduleId = command.ModuleId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var listing = await ModListings.GetOrCreateListingAsync(unitOfWrite, tenant, provider, providerModId, null, ct2);

            var module = ModuleEntity.Create(tenant, moduleId);

            await unitOfWrite.AddOrIgnoreAsync(ModLinkedModuleEntity.Create(
                listing, module, ModToModuleLinkType.ByStaff, timeProvider.GetCurrentInstant(), userId), ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}