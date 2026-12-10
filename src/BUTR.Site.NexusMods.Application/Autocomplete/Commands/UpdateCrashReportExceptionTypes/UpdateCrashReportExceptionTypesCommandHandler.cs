using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportExceptionTypes;

internal sealed class UpdateCrashReportExceptionTypesCommandHandler(
    IAutocompleteService autocompleteService) : IAppCommandHandler<UpdateCrashReportExceptionTypesCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateCrashReportExceptionTypesCommand query, CancellationToken ct) =>
        await autocompleteService.RebuildAsync((CrashReportToExceptionTypeEntity x) => x.ExceptionTypeId, ct);
}