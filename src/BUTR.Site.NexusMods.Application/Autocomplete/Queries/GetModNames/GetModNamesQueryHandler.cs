using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModNames;

internal sealed class GetModNamesQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetModNamesQuery, List<ModNameSuggestionModel>?>
{
    public async ValueTask<Result<List<ModNameSuggestionModel>?>> Handle(GetModNamesQuery query, CancellationToken ct)
    {
        var pattern = query.ModName.Trim().ToLowerInvariant();
        if (pattern.Length < 2)
            return new List<ModNameSuggestionModel>();

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var listings = await unitOfRead.Query<ModListingEntity>()
            .Select(x => new { Name = (string) x.Name, Provider = x.ModProviderType, Id = (string) x.ProviderModId })
            .Where(x => x.Name != string.Empty && x.Name.ToLower().Contains(pattern))
            .OrderBy(x => x.Name)
            .Take(10)
            .ToListAsync(ct);

        return listings
            .Select(x => new ModNameSuggestionModel(x.Name, x.Provider, $"{(int) x.Provider}_{x.Id}"))
            .ToList();
    }
}