using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportModuleIdVersionPairs;

internal sealed class UpdateCrashReportModuleIdVersionPairsCommandHandler(
    IAutocompleteService autocompleteService) : IAppCommandHandler<UpdateCrashReportModuleIdVersionPairsCommand, int>
{
    /// <summary>
    /// Sourced from the denormalised pairs on the search row rather than from
    /// <c>CrashReportToModuleEntity</c>: that column is what the <c>Module</c> filter matches, so every
    /// suggestion is guaranteed to return at least one report. It also covers only involved modules,
    /// which is the same restriction the filter applies.
    /// </summary>
    public async ValueTask<Result<int>> Handle(UpdateCrashReportModuleIdVersionPairsCommand query, CancellationToken ct) =>
        await autocompleteService.RebuildByKeyAsync(
            AutocompleteKeys.CrashReportModuleIdVersionPair,
            (CrashReportSearchEntity x) => x.InvolvedModuleVersionPairs,
            ct);
}