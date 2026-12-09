using BUTR.Site.NexusMods.Application.Autocomplete.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Results;

using Mediator;

using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Queries;

internal abstract class AutocompleteStartsWithQueryHandlerBase<TQuery, TEntity, TPrimitive>(
    IAutocompleteService autocompleteService) : IAppQueryHandler<TQuery, List<TPrimitive>?>
    where TQuery : IQuery<Result<List<TPrimitive>?>>
    where TEntity : class, IEntity
{
    protected IAutocompleteService AutocompleteService { get; } = autocompleteService;

    protected abstract Expression<Func<TEntity, TPrimitive>> Property { get; }
    protected abstract string GetSearch(TQuery query);
    protected abstract TPrimitive From(string value);

    /// <summary>Virtual so a handler can serve a narrower, more accurate set when the query allows it.</summary>
    public virtual async ValueTask<Result<List<TPrimitive>?>> Handle(TQuery query, CancellationToken ct)
    {
        var result = await AutocompleteService.AutocompleteStartsWithAsync<TEntity, TPrimitive>(Property, GetSearch(query), ct);
        return result.Select(From).ToList();
    }
}