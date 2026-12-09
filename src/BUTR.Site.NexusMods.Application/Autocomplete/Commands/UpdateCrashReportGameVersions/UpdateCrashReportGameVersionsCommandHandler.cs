using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportGameVersions;

internal sealed class UpdateCrashReportGameVersionsCommandHandler(
    IAutocompleteService autocompleteService) : IAppCommandHandler<UpdateCrashReportGameVersionsCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateCrashReportGameVersionsCommand query, CancellationToken ct) =>
        await autocompleteService.RebuildAsync((CrashReportEntity x) => x.GameVersion, ct);
}