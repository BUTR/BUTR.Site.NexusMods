using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportModuleVersions;

internal sealed class UpdateCrashReportModuleVersionsCommandHandler(
    IAutocompleteService autocompleteService) : IAppCommandHandler<UpdateCrashReportModuleVersionsCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateCrashReportModuleVersionsCommand query, CancellationToken ct) =>
        await autocompleteService.RebuildAsync((CrashReportToModuleEntity x) => x.ModuleVersion, ct);
}