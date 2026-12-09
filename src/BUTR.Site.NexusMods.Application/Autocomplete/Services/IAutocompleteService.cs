using BUTR.Site.NexusMods.Domain;

using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Services;

internal interface IAutocompleteService
{
    Task<List<string>> AutocompleteStartsWithAsync<TEntity, TParameter>(Expression<Func<TEntity, TParameter>> property, string value, CancellationToken ct)
        where TEntity : class, IEntity;

    /// <summary>
    /// Lookup against an explicitly named set, for values that are not a single entity property;
    /// see <see cref="AutocompleteKeys"/>.
    /// </summary>
    Task<List<string>> AutocompleteByKeyAsync(string key, string value, int take, CancellationToken ct);

    Task<int> RebuildAsync<TEntity, TParameter>(Expression<Func<TEntity, TParameter>> property, CancellationToken ct)
        where TEntity : class, IEntity;

    /// <summary>
    /// Rebuild for an explicitly named set drawn from a collection column; each element becomes one
    /// suggestion.
    /// </summary>
    Task<int> RebuildByKeyAsync<TEntity>(string key, Expression<Func<TEntity, IEnumerable<string>>> valuesSelector, CancellationToken ct)
        where TEntity : class, IEntity;

    string GenerateName<TEntity, TParameter>(Expression<Func<TEntity, TParameter>> property)
        where TEntity : class, IEntity;
}