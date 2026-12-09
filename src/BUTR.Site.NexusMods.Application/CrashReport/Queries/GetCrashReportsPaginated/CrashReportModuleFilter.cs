using BUTR.Site.NexusMods.Domain.Entities;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;

internal static class CrashReportModuleFilter
{
    internal static readonly Regex UnescapedComma = new(@"(?<!\\),", RegexOptions.Compiled);

    /// <summary>
    /// <c>Module</c> is the canonical module filter and takes either <c>Bannerlord.Harmony</c> or
    /// <c>Bannerlord.Harmony@v1.0.0</c>, one term whether or not a version is pinned. The remaining names
    /// are aliases kept for saved views and external callers; new callers should use <c>Module</c>.
    /// Order matters: longer names must be tried before their prefixes, or <c>ModuleIds@=x</c> would parse
    /// as <c>Module</c> with the value <c>Ids@=x</c>.
    /// </summary>
    private static readonly string[] HandledFields =
        ["InvolvedModuleIds", "ModuleIds", "ModuleVersionPairs", "ModuleVersions", "ModPairs", "Module"];

    /// <summary>
    /// The grouped rollup additionally resolves <c>GameVersion</c> here, because a group holds the set of
    /// versions its reports came from: the sort/filter DSL would look for a scalar property and drop the
    /// term. The report-level path leaves it to the DSL, where it is a scalar.
    /// </summary>
    private static readonly string[] HandledGroupFields = [.. HandledFields, "GameVersion"];

    // Longest first, so "!@=*" is not read as "!@=" with a value starting in "*".
    private static readonly string[] Operators =
        ["!@=*", "!_-=*", "!_=*", "!=*", "!@=", "!_-=", "!_=", "==*", "@=*", "_-=*", "_=*", "==", "!=", ">=", "<=", "@=", "_-=", "_=", ">", "<"];

    internal enum Match
    {
        /// <summary>The array holds the value.</summary>
        Element,
        /// <summary>An element contains the value.</summary>
        Substring,
        StartsWith,
        EndsWith,
    }

    internal readonly record struct Term(string Field, Match Match, bool IgnoreCase, bool Negated, string Value);

    public static (Expression<Func<CrashReportSearchEntity, bool>>? Predicate, string? Remaining, string? Error) Extract(string? filters) =>
        Extract(filters, HandledFields, Build);

    /// <summary>
    /// The same extraction against the per-fingerprint rollup. A fingerprint's involved modules and
    /// versions are part of its hash, so they are group-level data and the grouped view can answer the
    /// identical filter; see <see cref="CrashReportGroupSearchEntity.InvolvedModuleIds"/>.
    /// </summary>
    public static (Expression<Func<CrashReportGroupSearchEntity, bool>>? Predicate, string? Remaining, string? Error) ExtractForGroups(string? filters) =>
        Extract(filters, HandledGroupFields, BuildForGroup);

    private static (Expression<Func<TEntity, bool>>? Predicate, string? Remaining, string? Error) Extract<TEntity>(
        string? filters,
        string[] fields,
        Func<Term, Expression<Func<TEntity, bool>>> build)
    {
        if (string.IsNullOrWhiteSpace(filters))
            return (null, filters, null);

        Expression<Func<TEntity, bool>>? predicate = null;
        var leftover = new List<string>();

        foreach (var rawTerm in UnescapedComma.Split(filters))
        {
            if (string.IsNullOrWhiteSpace(rawTerm))
                continue;

            var (term, error) = TryParse(rawTerm.Trim(), fields);
            if (error is not null)
                return (null, null, error);
            if (term is null)
            {
                leftover.Add(rawTerm);
                continue;
            }

            var parsed = build(term.Value);
            predicate = predicate is null ? parsed : predicate.AndAlso(parsed);
        }

        var remaining = leftover.Count > 0 ? string.Join(",", leftover) : null;
        return (predicate, remaining, null);
    }

    internal static (Term? Term, string? Error) TryParse(string term, string[] fields)
    {
        foreach (var field in fields)
        {
            if (!term.StartsWith(field, StringComparison.Ordinal))
                continue;

            var rest = term[field.Length..];
            var op = Array.Find(Operators, x => rest.StartsWith(x, StringComparison.Ordinal));
            if (op is null)
                continue;

            var value = rest[op.Length..].Replace("\\,", ",").Trim();
            if (value.Length == 0)
                return (null, $"Filter '{field}' needs a value.");

            var positive = op.TrimStart('!').TrimEnd('*');
            Match? match = positive switch
            {
                "==" or "=" => Match.Element,
                "@=" => field == "GameVersion" ? Match.Substring : Match.Element,
                "_=" => Match.StartsWith,
                "_-=" => Match.EndsWith,
                _ => null,
            };
            if (match is null)
                return (null, $"Filter '{field}' does not support the '{op}' operator.");

            return (new Term(field, match.Value, op.EndsWith('*'), op.StartsWith('!'), value), null);
        }
        return (null, null);
    }

    // Exact element matches target a denormalised text[] column on the search row, so they translate to
    // array containment against a GIN index rather than a correlated subquery over crash_report_search_involved.
    private static Expression<Func<CrashReportSearchEntity, bool>> Build(Term term) => term.Field switch
    {
        "Module" => Module<CrashReportSearchEntity>(term, x => x.InvolvedModuleIds, x => x.InvolvedModuleVersionPairs),
        "InvolvedModuleIds" => Matching<CrashReportSearchEntity>(term, x => x.InvolvedModuleIds),
        "ModuleIds" => Matching<CrashReportSearchEntity>(term, x => x.ModuleIds),
        "ModuleVersions" => Matching<CrashReportSearchEntity>(term, x => x.InvolvedModuleVersions),
        "ModPairs" => Matching<CrashReportSearchEntity>(term, x => x.ModPairs),
        "ModuleVersionPairs" => Matching<CrashReportSearchEntity>(term, x => x.InvolvedModuleVersionPairs),
        _ => throw new ArgumentOutOfRangeException(nameof(term), term.Field, null),
    };

    /// <summary>
    /// The rollup carries the group's involved arrays plus the module / mod-pair unions, so every field the
    /// report-level filter understands has an equivalent here. A bare version has no group-level column and
    /// is matched against the version half of the pairs.
    /// </summary>
    private static Expression<Func<CrashReportGroupSearchEntity, bool>> BuildForGroup(Term term) => term.Field switch
    {
        "Module" => Module<CrashReportGroupSearchEntity>(term, g => g.InvolvedModuleIds, g => g.InvolvedModuleVersionPairs),
        "InvolvedModuleIds" => Matching<CrashReportGroupSearchEntity>(term, g => g.InvolvedModuleIds),
        "ModuleIds" => Matching<CrashReportGroupSearchEntity>(term, g => g.ModuleIds),
        "ModuleVersions" => Matching<CrashReportGroupSearchEntity>(VersionHalfOfPair(term), g => g.InvolvedModuleVersionPairs),
        "ModPairs" => Matching<CrashReportGroupSearchEntity>(term, g => g.ModPairs),
        "ModuleVersionPairs" => Matching<CrashReportGroupSearchEntity>(term, g => g.InvolvedModuleVersionPairs),
        // "a report in this group ran that game version"; the group itself may span several.
        "GameVersion" => Matching<CrashReportGroupSearchEntity>(term, g => g.GameVersions),
        _ => throw new ArgumentOutOfRangeException(nameof(term), term.Field, null),
    };

    /// <summary>
    /// The unified module filter. A value with an '@' is ambiguous, since a module id may itself contain one:
    /// it matches either a module with that id or that module pinned at that version.
    /// </summary>
    private static Expression<Func<TEntity, bool>> Module<TEntity>(Term term, Expression<Func<TEntity, string[]>> ids, Expression<Func<TEntity, string[]>> pairs)
    {
        var positive = term with { Negated = false };
        var match = term.Value.IndexOf('@') > 0
            ? Matching(positive, ids).OrElse(Matching(positive, pairs))
            : Matching(positive, ids);
        return term.Negated ? match.Not() : match;
    }

    // Pairs are "id@version", so a version is matched after the separator.
    private static Term VersionHalfOfPair(Term term) => term.Match switch
    {
        Match.Element => term with { Match = Match.EndsWith, Value = "@" + term.Value },
        Match.StartsWith => term with { Match = Match.Substring, Value = "@" + term.Value },
        _ => term,
    };

    private static Expression<Func<TEntity, bool>> Matching<TEntity>(Term term, Expression<Func<TEntity, string[]>> column)
    {
        var value = term.Value;
        var lowered = value.ToLowerInvariant();

        Expression<Func<string[], bool>> element = (term.IgnoreCase, term.Match) switch
        {
            (false, Match.Element) => a => a.Contains(value),
            (true, Match.Element) => a => a.Any(e => e.ToLower() == lowered),
            (false, Match.Substring) => a => a.Any(e => e.Contains(value)),
            (true, Match.Substring) => a => a.Any(e => e.ToLower().Contains(lowered)),
            (false, Match.StartsWith) => a => a.Any(e => e.StartsWith(value)),
            (true, Match.StartsWith) => a => a.Any(e => e.ToLower().StartsWith(lowered)),
            (false, Match.EndsWith) => a => a.Any(e => e.EndsWith(value)),
            (true, Match.EndsWith) => a => a.Any(e => e.ToLower().EndsWith(lowered)),
            _ => throw new ArgumentOutOfRangeException(nameof(term)),
        };

        var body = new ReplaceParameter(element.Parameters[0], column.Body).Visit(element.Body);
        var predicate = Expression.Lambda<Func<TEntity, bool>>(body, column.Parameters[0]);
        return term.Negated ? predicate.Not() : predicate;
    }

    internal static Expression<Func<T, bool>> AndAlso<T>(this Expression<Func<T, bool>> left, Expression<Func<T, bool>> right) =>
        Combine(left, right, Expression.AndAlso);

    private static Expression<Func<T, bool>> OrElse<T>(this Expression<Func<T, bool>> left, Expression<Func<T, bool>> right) =>
        Combine(left, right, Expression.OrElse);

    private static Expression<Func<T, bool>> Not<T>(this Expression<Func<T, bool>> predicate) =>
        Expression.Lambda<Func<T, bool>>(Expression.Not(predicate.Body), predicate.Parameters);

    private static Expression<Func<T, bool>> Combine<T>(Expression<Func<T, bool>> left, Expression<Func<T, bool>> right, Func<Expression, Expression, BinaryExpression> combine)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var body = combine(
            new ReplaceParameter(left.Parameters[0], parameter).Visit(left.Body),
            new ReplaceParameter(right.Parameters[0], parameter).Visit(right.Body));
        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private sealed class ReplaceParameter(ParameterExpression from, Expression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
