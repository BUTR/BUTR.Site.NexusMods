using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateLinkedModuleIdsMods;

internal sealed class UpdateLinkedModuleIdsModsCommandHandler(
    IAutocompleteService autocompleteService) : IAppCommandHandler<UpdateLinkedModuleIdsModsCommand, int>
{
    /// <summary>
    /// Only the unscoped set is built; the lookup derives its key from the property alone, so per-provider sets
    /// would need a named key via <see cref="AutocompleteKeys"/> and <c>AutocompleteByKeyAsync</c>.
    /// </summary>
    public async ValueTask<Result<int>> Handle(UpdateLinkedModuleIdsModsCommand query, CancellationToken ct) =>
        await autocompleteService.RebuildAsync((ModLinkedModuleEntity x) => x.ModuleId, ct);
}