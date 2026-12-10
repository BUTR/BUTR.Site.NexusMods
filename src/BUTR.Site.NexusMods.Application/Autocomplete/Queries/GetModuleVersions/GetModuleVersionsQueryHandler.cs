using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleVersions;

internal sealed class GetModuleVersionsQueryHandler(IAutocompleteService autocompleteService)
    : AutocompleteStartsWithQueryHandlerBase<GetModuleVersionsQuery, CrashReportToModuleEntity, ModuleVersion>(autocompleteService)
{
    /// <summary>
    /// Higher than the unscoped default: a partially typed version of a widely used module can still match
    /// dozens of entries, so ten would hide most of the range being scanned.
    /// </summary>
    private const int ScopedTake = 25;

    protected override Expression<Func<CrashReportToModuleEntity, ModuleVersion>> Property => x => x.ModuleVersion;
    protected override string GetSearch(GetModuleVersionsQuery query) => query.ModuleVersion;
    protected override ModuleVersion From(string value) => ModuleVersion.From(value);

    public override async ValueTask<Result<List<ModuleVersion>?>> Handle(GetModuleVersionsQuery query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query.ModuleId))
            return await base.Handle(query, ct);

        // Scoped lookup goes through the ModuleId@Version set, where the '@' anchors the module id and
        // every entry is a pair that occurs in a real report.
        var prefix = $"{query.ModuleId}@";
        var pairs = await AutocompleteService.AutocompleteByKeyAsync(
            AutocompleteKeys.CrashReportModuleIdVersionPair,
            prefix + query.ModuleVersion,
            ScopedTake,
            ct);

        // The store matches on substring, so a module id that merely ends with the requested one
        // (Foo.Bannerlord.ButterLib vs Bannerlord.ButterLib) would slip through; the prefix is required.
        return pairs
            .Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(x => ModuleVersion.From(x[prefix.Length..]))
            .ToList();
    }
}