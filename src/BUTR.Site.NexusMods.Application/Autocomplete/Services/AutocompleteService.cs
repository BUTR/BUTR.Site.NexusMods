using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using System.Linq.Expressions;
using System.Reflection;

namespace BUTR.Site.NexusMods.Application.Autocomplete.Services;

[ScopedService<IAutocompleteService>]
internal class AutocompleteService(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAutocompleteService
{
    private const int DefaultTake = 10;

    public Task<List<string>> AutocompleteStartsWithAsync<TEntity, TParameter>(Expression<Func<TEntity, TParameter>> property, string value, CancellationToken ct)
        where TEntity : class, IEntity =>
        AutocompleteByKeyAsync(GenerateName(property), value, DefaultTake, ct);

    public async Task<List<string>> AutocompleteByKeyAsync(string key, string value, int take, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var pattern = value.Trim().ToLowerInvariant();
        if (pattern.Length < 2)
            return [];

        return await unitOfRead.Query<AutocompleteEntity>()
            .Where(x => x.Type == key)
            .Where(x => x.Value.ToLower().Contains(pattern))
            .Select(x => x.Value)
            .OrderBy(x => x)
            .Take(take)
            .ToListAsync(ct);
    }

    public Task<int> RebuildAsync<TEntity, TParameter>(Expression<Func<TEntity, TParameter>> property, CancellationToken ct)
        where TEntity : class, IEntity =>
        RebuildCoreAsync(property, GenerateName(property), null, ct);

    public async Task<int> RebuildByKeyAsync<TEntity>(string key, Expression<Func<TEntity, IEnumerable<string>>> valuesSelector, CancellationToken ct)
        where TEntity : class, IEntity
    {
        var tenantId = tenantContextAccessor.Current;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        // SelectMany over a text[] column becomes an `unnest` lateral join, so the distinct set is
        // computed by the database rather than by streaming every row into memory.
        var values = await unitOfWrite.Query<TEntity>().SelectMany(valuesSelector).Distinct().ToListAsync(ct);

        var entities = values.Select(value => AutocompleteEntity.Create(new AutocompleteDto
        {
            TenantId = tenantId,
            Type = key,
            Value = value,
        })).ToList();

        return await unitOfWrite.ReplaceAllAsync(x => x.Type == key, entities, ct);
    }

    private async Task<int> RebuildCoreAsync<TEntity, TParameter>(
        Expression<Func<TEntity, TParameter>> property,
        string key,
        Expression<Func<TEntity, bool>>? filter,
        CancellationToken ct)
        where TEntity : class, IEntity
    {
        var tenantId = tenantContextAccessor.Current;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var query = unitOfWrite.Query<TEntity>();
        if (filter is not null)
            query = query.Where(filter);

        var valueSelector = ToStringSelector(property);
        var values = await query.Select(valueSelector).Distinct().ToListAsync(ct);

        var entities = values.Select(value => AutocompleteEntity.Create(new AutocompleteDto
        {
            TenantId = tenantId,
            Type = key,
            Value = value,
        })).ToList();

        return await unitOfWrite.ReplaceAllAsync(x => x.Type == key, entities, ct);
    }

    private static Expression<Func<TEntity, string>> ToStringSelector<TEntity, TParameter>(Expression<Func<TEntity, TParameter>> property)
    {
        if (typeof(TParameter) == typeof(string))
            return (Expression<Func<TEntity, string>>) (object) property;

        var body = Expression.Convert(property.Body, typeof(string));
        return Expression.Lambda<Func<TEntity, string>>(body, property.Parameters);
    }

    public string GenerateName<TEntity, TParameter>(Expression<Func<TEntity, TParameter>> property)
        where TEntity : class, IEntity
    {
        return property is LambdaExpression { Body: MemberExpression { Member: PropertyInfo propertyInfo } }
            ? $"{propertyInfo.DeclaringType!.Name}.{propertyInfo.Name}"
            : string.Empty;
    }

}