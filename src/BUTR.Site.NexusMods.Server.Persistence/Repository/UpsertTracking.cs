using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace BUTR.Site.NexusMods.Server.Persistence.Repository;

/// <summary>
/// Change-tracker bookkeeping for rows written outside <see cref="DbContext.SaveChanges()"/>.
/// Instances tracked before the write are never re-stated: their pending changes belong to the caller.
/// </summary>
internal static class UpsertTracking
{
    private static readonly MethodInfo FindTrackedOfMethod = typeof(UpsertTracking).GetMethod(nameof(FindTrackedOf), BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly ConcurrentDictionary<Type, Func<DbContext, object?[], object?>> Finders = new();

    /// <summary>
    /// Tracks the written graph as <see cref="EntityState.Unchanged"/>, skipping anything already tracked and any
    /// instance whose key is already tracked under another instance.
    /// </summary>
    public static void TrackAsUnchanged(DbContext dbContext, object root)
    {
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<object>();
        pending.Push(root);

        while (pending.TryPop(out var entity))
        {
            if (!visited.Add(entity))
                continue;

            var entry = dbContext.Entry(entity);
            if (entry.State != EntityState.Detached)
                continue;
            if (!entry.Metadata.IsOwned() && FindTracked(dbContext, entry) is not null)
                continue;

            entry.State = EntityState.Unchanged;

            foreach (var related in RelatedOf(entry))
                pending.Push(related);
        }
    }

    /// <summary>
    /// Stops tracking a different instance that holds <paramref name="entry"/>'s key; the write superseded it.
    /// </summary>
    public static void DetachSuperseded(DbContext dbContext, EntityEntry entry)
    {
        if (entry.State != EntityState.Detached)
            return;

        if (FindTracked(dbContext, entry) is { } tracked)
            DetachWithOwned(dbContext.Entry(tracked));
    }

    /// <summary>
    /// A row the write inserted must not be inserted again by <see cref="DbContext.SaveChanges()"/>.
    /// </summary>
    public static void DetachIfAdded(DbContext dbContext, object entity)
    {
        var entry = dbContext.Entry(entity);
        if (entry.State == EntityState.Added)
            DetachWithOwned(entry);
    }

    private static void DetachWithOwned(EntityEntry entry)
    {
        var owned = entry.Navigations
            .Where(x => x.Metadata.TargetEntityType.IsOwned())
            .SelectMany(ValuesOf)
            .ToArray();

        entry.State = EntityState.Detached;

        foreach (var dependent in owned)
        {
            var dependentEntry = entry.Context.Entry(dependent);
            if (dependentEntry.State != EntityState.Detached)
                DetachWithOwned(dependentEntry);
        }
    }

    private static IEnumerable<object> RelatedOf(EntityEntry entry) => entry.Navigations.SelectMany(ValuesOf);

    private static IEnumerable<object> ValuesOf(NavigationEntry navigation) => navigation switch
    {
        CollectionEntry { CurrentValue: { } collection } => collection.Cast<object?>().OfType<object>(),
        ReferenceEntry { CurrentValue: { } value } => [value],
        _ => [],
    };

    private static object? FindTracked(DbContext dbContext, EntityEntry entry)
    {
        var metadata = entry.Metadata;
        if (metadata.HasSharedClrType || metadata.FindPrimaryKey() is not { } key)
            return null;

        var keyValues = key.Properties.Select(x => entry.Property(x.Name).CurrentValue).ToArray();
        if (Array.Exists(keyValues, x => x is null))
            return null;

        var finder = Finders.GetOrAdd(metadata.ClrType, static type =>
            FindTrackedOfMethod.MakeGenericMethod(type).CreateDelegate<Func<DbContext, object?[], object?>>());
        var tracked = finder(dbContext, keyValues);
        return ReferenceEquals(tracked, entry.Entity) ? null : tracked;
    }

    private static object? FindTrackedOf<TEntity>(DbContext dbContext, object?[] keyValues) where TEntity : class =>
        dbContext.Set<TEntity>().Local.FindEntryUntyped(keyValues)?.Entity;
}
