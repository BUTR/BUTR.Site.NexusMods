using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportModuleIds;

internal sealed class UpdateCrashReportModuleIdsCommandHandler(
    IAutocompleteService autocompleteService) : IAppCommandHandler<UpdateCrashReportModuleIdsCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateCrashReportModuleIdsCommand query, CancellationToken ct) =>
        await autocompleteService.RebuildAsync((CrashReportToModuleEntity x) => x.ModuleId, ct);
}