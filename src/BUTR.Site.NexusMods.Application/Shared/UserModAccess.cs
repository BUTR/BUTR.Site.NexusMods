using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.Shared;

public static class UserModAccess
{
    public static IQueryable<ModListingEntity> OwnedListings(IQueryContext queryContext, AppUserId userId) =>
        queryContext.Query<ModListingEntity>().Where(l => l.IntegrationLinks.Any(il => il.Integration.UserId == userId));

    public static IQueryable<ModId> LinkedModIds(IQueryContext queryContext, AppUserId userId) =>
        queryContext.Query<AppUserLinkedModEntity>().Where(x => x.UserId == userId).Select(x => x.ModId)
            .Union(OwnedListings(queryContext, userId).Where(l => l.ModId != null).Select(l => l.ModId!.Value));

    /// <summary>The listings whose linked modules and mod pairs grant the user crash-report visibility.</summary>
    public static IQueryable<ModListingEntity> UserListings(IQueryContext queryContext, AppUserId userId)
    {
        var modIds = LinkedModIds(queryContext, userId);
        return queryContext.Query<ModListingEntity>().Where(l =>
            (l.ModId != null && modIds.Contains(l.ModId.Value))
            || l.IntegrationLinks.Any(il => il.Integration.UserId == userId));
    }

    /// <summary>
    /// The inverse of <see cref="LoadCrashReportVisibilityAsync"/> without the per-report feedback grant: the users who
    /// would see a report carrying any of these modules or mod pairs. It grants through the same paths, so keep the two
    /// in step: modules the user linked directly, and the linked modules and mod pair of every listing in
    /// <see cref="UserListings"/> (owned by the user, or grouped under a mod in <see cref="LinkedModIds"/>).
    /// </summary>
    public static IQueryable<AppUserId> UsersSeeingModules(
        IQueryContext queryContext,
        IReadOnlyCollection<ModuleId> moduleIds,
        IReadOnlyCollection<(ModProviderType ProviderType, ModProviderModId ProviderModId)> modPairs)
    {
        var moduleIdArray = moduleIds.Distinct().ToArray();

        var matchedListings = queryContext.Query<ModListingEntity>()
            .Where(l => l.LinkedModules.Any(m => moduleIdArray.Contains(m.ModuleId)));
        foreach (var pairs in modPairs.GroupBy(x => x.ProviderType))
        {
            var providerType = pairs.Key;
            var providerModIds = pairs.Select(x => x.ProviderModId).Distinct().ToArray();
            matchedListings = matchedListings.Union(queryContext.Query<ModListingEntity>()
                .Where(l => l.ModProviderType == providerType && providerModIds.Contains(l.ProviderModId)));
        }

        var matchedModIds = matchedListings.Where(l => l.ModId != null).Select(l => l.ModId!.Value);

        var listingOwners = matchedListings
            .Union(queryContext.Query<ModListingEntity>().Where(l => l.ModId != null && matchedModIds.Contains(l.ModId.Value)))
            .SelectMany(l => l.IntegrationLinks)
            .Select(il => il.Integration.UserId);
        var modLinkers = queryContext.Query<AppUserLinkedModEntity>()
            .Where(x => matchedModIds.Contains(x.ModId))
            .Select(x => x.UserId);
        var moduleLinkers = queryContext.Query<AppUserLinkedModuleEntity>()
            .Where(x => moduleIdArray.Contains(x.ModuleId))
            .Select(x => x.UserId);

        return listingOwners.Union(modLinkers).Union(moduleLinkers);
    }

    public sealed record CrashReportVisibilityInputs(string[] VisibleModuleIds, List<string> ModPairStrings, CrashReportId[] OwnFeedbackCrashReportIds);

    public static async Task<CrashReportVisibilityInputs> LoadCrashReportVisibilityAsync(IQueryContext queryContext, AppUserId userId, CancellationToken ct)
    {
        var userListings = UserListings(queryContext, userId);

        var modPairStrings = (await userListings
                .Select(l => new { l.ModProviderType, l.ProviderModId })
                .ToListAsync(ct))
            .Select(x => $"{(int) x.ModProviderType}_{x.ProviderModId}")
            .ToList();

        var moduleIdsFromMods = userListings.SelectMany(l => l.LinkedModules).Select(mlm => mlm.ModuleId);
        var userLinkedModuleIds = queryContext.Query<AppUserLinkedModuleEntity>()
            .Where(x => x.UserId == userId)
            .Select(x => x.ModuleId);
        var visibleModuleIds = await moduleIdsFromMods.Union(userLinkedModuleIds).Select(x => (string) x).ToArrayAsync(ct);

        // Fetched as a list instead of a correlated EXISTS in the predicate: the subquery makes the plan
        // non-parallelisable and slows the paging COUNT. A user only has feedback on reports they triaged, so the list
        // is small enough to pass as a parameter.
        var ownFeedbackCrashReportIds = await queryContext.Query<AppUserCrashReportFeedbackEntity>()
            .Where(x => x.UserId == userId)
            .Select(x => x.CrashReportId)
            .ToArrayAsync(ct);

        return new CrashReportVisibilityInputs(visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds);
    }

    public static Expression<Func<CrashReportSearchEntity, bool>> BuildCrashReportVisibilityFilter(string[] visibleModuleIds, List<string> modPairStrings, CrashReportId[] ownFeedbackCrashReportIds) =>
        x => ownFeedbackCrashReportIds.Contains(x.Id)
             || x.ModuleIds.Intersect(visibleModuleIds).Any()
             || x.ModPairs.Intersect(modPairStrings).Any();

    public static async Task<Expression<Func<CrashReportSearchEntity, bool>>> LoadCrashReportVisibilityFilterAsync(
        IQueryContext queryContext,
        AppUserId userId,
        bool isStaff,
        CancellationToken ct)
    {
        if (isStaff)
            return _ => true;

        var (visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds) = await LoadCrashReportVisibilityAsync(queryContext, userId, ct);
        return BuildCrashReportVisibilityFilter(visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds);
    }

    /// <summary>
    /// Group-level visibility over the rollup: a group is visible when at least one member report would be. The
    /// rollup's module/mod-pair arrays are the union over members, so array overlap against them is that test; the
    /// per-report feedback grant becomes a fingerprint grant resolved up front.
    /// </summary>
    public static async Task<Expression<Func<CrashReportGroupSearchEntity, bool>>> LoadCrashReportGroupVisibilityFilterAsync(
        IQueryContext queryContext,
        AppUserId userId,
        bool isStaff,
        CancellationToken ct)
    {
        if (isStaff)
            return _ => true;

        var (visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds) = await LoadCrashReportVisibilityAsync(queryContext, userId, ct);

        var ownFeedbackFingerprints = ownFeedbackCrashReportIds.Length == 0
            ? []
            : await queryContext.Query<CrashReportSearchEntity>()
                .Where(s => ownFeedbackCrashReportIds.Contains(s.Id))
                .Select(s => s.Fingerprint)
                .Distinct()
                .ToArrayAsync(ct);

        return BuildCrashReportGroupVisibilityFilter(visibleModuleIds, modPairStrings, ownFeedbackFingerprints);
    }

    public static Expression<Func<CrashReportGroupSearchEntity, bool>> BuildCrashReportGroupVisibilityFilter(string[] visibleModuleIds, List<string> modPairStrings, string[] ownFeedbackFingerprints) =>
        g => ownFeedbackFingerprints.Contains(g.Fingerprint)
             || g.ModuleIds.Intersect(visibleModuleIds).Any()
             || g.ModPairs.Intersect(modPairStrings).Any();

    public static Expression<Func<EventLogEntity, bool>> BuildEventVisibilityFilter(string[] visibleModuleIds, List<string> modPairStrings) =>
        x => x.ModuleIds.Intersect(visibleModuleIds).Any()
             || x.ModPairs.Intersect(modPairStrings).Any();

    public static async Task<Expression<Func<EventLogEntity, bool>>> LoadEventVisibilityFilterAsync(
        IQueryContext queryContext,
        AppUserId userId,
        bool isStaff,
        CancellationToken ct)
    {
        if (isStaff)
            return _ => true;

        var (visibleModuleIds, modPairStrings, _) = await LoadCrashReportVisibilityAsync(queryContext, userId, ct);
        return BuildEventVisibilityFilter(visibleModuleIds, modPairStrings);
    }

    public static async Task<IReadOnlyList<ModuleId>> UsedModuleIdsAsync(IQueryContext queryContext, AppUserId userId, CancellationToken ct)
    {
        var userListings = UserListings(queryContext, userId);

        var moduleIdsFromMods = userListings.SelectMany(l => l.LinkedModules).Select(mlm => mlm.ModuleId);
        var userLinkedModuleIds = queryContext.Query<AppUserLinkedModuleEntity>().Where(x => x.UserId == userId).Select(x => x.ModuleId);

        return await moduleIdsFromMods.Union(userLinkedModuleIds).Distinct().ToListAsync(ct);
    }
}