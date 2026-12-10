using BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroup;
using BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroups;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetFingerprintBreakdown;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetCrashTriageEvents;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetEventsSince;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsForModule;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetOwnModules;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.Extensions.Options;

using ModelContextProtocol.Server;

using NodaTime;
using NodaTime.Text;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Mcp;

/// <summary>
/// MCP tools for automatic crash triage. Thin wrappers over the same command/query dispatchers the REST API uses,
/// so per-tenant visibility and authorization are enforced by the handlers. Callers authenticate with an API key
/// (X-Api-Key) and select the tenant with the Tenant header on the /mcp HTTP requests.
/// </summary>
[McpServerToolType]
public sealed class CrashTriageTools(
    IQueryDispatcher queryDispatcher,
    ICommandDispatcher commandDispatcher,
    ITenantContextAccessor tenantContextAccessor,
    IOptions<JsonSerializerOptions> jsonOptions)
{
    public const int MaxBatch = ResolveCrashReportGroupsCommand.MaxFingerprints;

    private const string Statuses = "Unresolved, NotMyFault, Known, Duplicate, CannotReproduce, Fixed";
    private const string UnknownStatus = "Unknown status. Use one of: " + Statuses + ".";

    private const string TimeFormat =
        "an ISO 8601 time with a zone, e.g. 2026-12-01T00:00:00Z (UTC) or 2026-12-01T02:00:00+02:00, or a date, " +
        "e.g. 2026-12-01, meaning 00:00 UTC that day";

    private JsonSerializerOptions Json => jsonOptions.Value;

    [McpServerTool(Name = "list_my_mods"), Description(
        "Returns the mods linked to your account and the module ids that make a crash report yours. A crash report " +
        "names modules by module id (e.g. Bannerlord.ButterLib); a report is yours when one of its module ids is in " +
        "moduleIds. Result: mods (one per listing: provider = NexusModsMod, SteamWorkshopItem or GitHubRepository; modId " +
        "= the provider's id; name, or null when unknown; url of the mod's page, or null when it cannot be built; " +
        "moduleIds = the module ids the site has linked to that mod, possibly empty), directModuleIds (module ids " +
        "linked to your account itself, not through a mod) and moduleIds (every module id above, de-duplicated and " +
        "sorted). These are the same mods and modules that decide which reports a non-staff account can see; a " +
        "report you gave feedback on stays visible without being in this list. For a staff account this still lists " +
        "only the mods and modules linked to that account, not everything staff can see.")]
    public async Task<string> ListMyMods(CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;

        var result = await queryDispatcher.QueryAsync(new GetOwnModulesQuery(), ct);
        return result.IsSuccess ? Serialize(result.Value) : Error(result.Error?.Message);
    }

    [McpServerTool(Name = "list_new_crash_reports"), Description(
        "Lists the crash-report events you may see, oldest first. Start with since_time (or nothing, for the oldest " +
        "event still kept); afterwards pass the returned cursor as since_cursor. Result: events, cursor, hasMore, " +
        "nextCursor. cursor is where the next call resumes: the last returned event's id, or the since_cursor you passed " +
        "when there was nothing new; it is null only when nothing was returned and no since_cursor was given. hasMore " +
        "is true when another page is already waiting. nextCursor is the last event's id only when hasMore is true, " +
        "otherwise null (kept for older callers; prefer cursor). Events are kept for 30 days, so a cursor older than " +
        "that is rejected with an error; restart with since_time. Each event has id, type (crash_report.created, or " +
        "crash_report.fingerprint.new for the first report of a fingerprint, which repeats the same report), tenant, " +
        "occurredAt (when the site ingested the report, UTC) and data. data holds CrashReportId, Url, GameVersion, " +
        "ExceptionType, Fingerprint (the fingerprint when the event was written; a later change to the fingerprint " +
        "calculation makes it stale) and, read now: UploadedAt (when the report was uploaded, UTC; occurredAt is up " +
        "to about an hour later in normal operation), CurrentFingerprint (the report's fingerprint now; use this one " +
        "for grouping and for the fingerprint tools), FingerprintStatus (your triage status of CurrentFingerprint, " +
        "the same value get_fingerprint_summary returns as status; Unresolved when you never set one), " +
        "InvolvedModuleIds and TopModule (as search_crash_reports rows have them), and IsBackfill (true when the " +
        "report was uploaded more than 24 hours before the site ingested it: a re-ingest of old reports, not a new " +
        "crash). These read-now members are null when the report has since been deleted; CurrentFingerprint and " +
        "FingerprintStatus are also null while the report's fingerprint is still being computed.")]
    public async Task<string> ListNewCrashReports(
        [Description("The cursor from a previous call's result. Returns the events after that event. Wins over since_time when both are given.")] string? since_cursor = null,
        [Description("Max events to return, 1-200 (default 100). Values outside are clamped.")] int? limit = null,
        [Description("Optional: only events involving this module id, e.g. RTSCamera.")] string? module_id = null,
        [Description("Optional: return events that occurred (were ingested by the site) at or after this time, " + TimeFormat + ". Ignored when since_cursor is given.")] string? since_time = null,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;

        EventId? since = null;
        if (!string.IsNullOrEmpty(since_cursor))
        {
            if (!Guid.TryParse(since_cursor, out var guid))
                return Error("since_cursor must be a GUID cursor value.");
            since = EventId.From(guid);
        }

        if (!TryParseTime(since_time, "since_time", out var sinceTime, out var timeError))
            return Error(timeError);

        var query = new GetCrashTriageEventsQuery(since, since is null ? sinceTime : null, limit ?? GetEventsSinceQuery.DefaultLimit, string.IsNullOrWhiteSpace(module_id) ? null : module_id);
        var result = await queryDispatcher.QueryAsync(query, ct);
        return result.IsSuccess ? Serialize(result.Value) : Error(result.Error?.Message);
    }

    [McpServerTool(Name = "list_fingerprints"), Description(
        "Lists crash fingerprint groups (collapsed by signature) visible to you, optionally filtered by triage status. " +
        "Each row has the fingerprint, exception type, top module, report count over all time (count), latest " +
        "occurrence and current status. Without active_from/active_to the rows are every visible group, newest " +
        "activity first unless sort says otherwise. With active_from and/or active_to only groups with at least one " +
        "report uploaded in that range are listed, and each row also has countInRange, the number of its reports " +
        "uploaded in the range; sort=count_in_range then answers \"what crashed most this week\". Counts cover every " +
        "report of a group, including ones you cannot open yourself. The result is a JSON array of rows.")]
    public async Task<string> ListFingerprints(
        [Description("Optional status filter: " + Statuses + ".")] string? status = null,
        [Description("1-based page number (default 1).")] int page = 1,
        [Description("Page size (default 20).")] int page_size = 20,
        [Description("Optional start of the upload-time range, inclusive: " + TimeFormat + ".")] string? active_from = null,
        [Description("Optional end of the upload-time range, exclusive: " + TimeFormat + ". Must be after active_from.")] string? active_to = null,
        [Description("Optional row order: latest (default; newest activity first), count (most reports over all time first) or count_in_range (most reports in the range first; needs active_from or active_to).")] string? sort = null,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;

        string? filters = null;
        if (!string.IsNullOrEmpty(status))
        {
            if (!Enum.TryParse<CrashReportFingerprintStatus>(status, ignoreCase: true, out var parsed))
                return Error(UnknownStatus);
            filters = $"Status=={parsed}";
        }

        if (!TryParseRange(active_from, "active_from", active_to, "active_to", out var from, out var to, out var rangeError))
            return Error(rangeError);
        var hasRange = from is not null || to is not null;

        var sorts = sort?.Trim().ToLowerInvariant() switch
        {
            null or "" or "latest" => "-Latest",
            "count" => "-Count",
            "count_in_range" when hasRange => "-CountInRange",
            "count_in_range" => null,
            _ => "",
        };
        if (sorts is null) return Error("sort=count_in_range needs active_from or active_to.");
        if (sorts.Length == 0) return Error("Unknown sort. Use one of: latest, count, count_in_range.");

        var pageNumber = (uint) Math.Max(1, page);
        var pageSize = (uint) Math.Clamp(page_size, 1, 200);

        if (!hasRange)
        {
            var query = new GetCrashReportsGroupedQuery { Filters = filters, Sorts = sorts, Page = pageNumber, PageSize = pageSize };
            var result = await queryDispatcher.QueryAsync(query, ct);
            return result.IsSuccess ? Serialize(result.Value?.Items) : Error(result.Error?.Message);
        }

        var rangeQuery = new GetCrashReportGroupsActiveBetweenQuery
        {
            Filters = filters,
            Sorts = sorts,
            Page = pageNumber,
            PageSize = pageSize,
            ActiveFrom = from,
            ActiveTo = to,
        };
        var rangeResult = await queryDispatcher.QueryAsync(rangeQuery, ct);
        return rangeResult.IsSuccess ? Serialize(rangeResult.Value?.Items) : Error(rangeResult.Error?.Message);
    }

    [McpServerTool(Name = "get_fingerprint_summary"), Description(
        "Returns the summary for a single crash fingerprint group: exception type, top module, report count, latest " +
        "occurrence and current triage status. For many fingerprints use get_fingerprint_summaries.")]
    public async Task<string> GetFingerprintSummary(
        [Description("The fingerprint (crash signature) to summarize.")] string fingerprint,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (string.IsNullOrWhiteSpace(fingerprint)) return Error("fingerprint is required.");

        var query = new GetCrashReportsGroupedQuery
        {
            Filters = $"Fingerprint=={Escape(fingerprint)}",
            Sorts = null,
            Page = 1,
            PageSize = 1,
        };
        var result = await queryDispatcher.QueryAsync(query, ct);
        if (result.IsFailure) return Error(result.Error.Message);

        var group = result.Value?.Items is { Length: > 0 } items ? items[0] : null;
        return group is null ? Error(NotVisible) : Serialize(group);
    }

    [McpServerTool(Name = "get_fingerprint_summaries"), Description(
        "Returns the summaries of up to 200 crash fingerprint groups in one call: for each, the same summary " +
        "get_fingerprint_summary returns (fingerprint, exceptionType, topModule, topModuleVersion, gameVersions, count, " +
        "latest, status = your triage status). Result: {\"items\": [...]}, one item per distinct fingerprint in the " +
        "order given. An item is {\"fingerprint\", \"summary\"} when the group is visible to you, or {\"fingerprint\", " +
        "\"error\"} when it is not visible or not a well-formed fingerprint; one failed item does not fail the call.")]
    public async Task<string> GetFingerprintSummaries(
        [Description("The fingerprints to summarize, 1-200. A fingerprint is 1 to 32 letters and digits, as the other tools return it.")] string[] fingerprints,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (ValidateBatch(fingerprints) is { } batchError) return Error(batchError);

        var distinct = fingerprints.Select(x => x?.Trim() ?? string.Empty).Distinct(StringComparer.Ordinal).ToArray();
        var wellFormed = distinct.Where(ResolveCrashReportGroupsCommand.IsFingerprint).ToArray();

        var found = new Dictionary<string, object>(StringComparer.Ordinal);
        if (wellFormed.Length > 0)
        {
            // Well-formed fingerprints are letters and digits only, so they need no escaping as alternatives.
            var query = new GetCrashReportsGroupedQuery
            {
                Filters = $"Fingerprint=={string.Join('|', wellFormed)}",
                Sorts = null,
                Page = 1,
                PageSize = (uint) wellFormed.Length,
            };
            var result = await queryDispatcher.QueryAsync(query, ct);
            if (result.IsFailure) return Error(result.Error.Message);
            foreach (var group in result.Value?.Items ?? [])
                found[group.Fingerprint] = group;
        }

        var items = distinct.Select(x => found.TryGetValue(x, out var summary)
            ? (object) new { fingerprint = x, summary }
            : new { fingerprint = x, error = ResolveCrashReportGroupsCommand.IsFingerprint(x) ? NotVisible : ResolveCrashReportGroupsCommand.NotAFingerprint });
        return Serialize(new { items });
    }

    [McpServerTool(Name = "get_fingerprint_breakdown"), Description(
        "Returns what varies and what does not between the reports of one fingerprint group, over all time: report " +
        "count, first and last seen, reports per week for the last 12 weeks (oldest first), game versions with counts, " +
        "involved modules with counts and, per version, count, first seen and last seen (a version's lastSeen answers " +
        "whether the crash stopped after an update), non-official modules loaded in every report (commonModules), " +
        "the innermost exception messages with counts, and the 5 newest reports. Every list holds at most 20 " +
        "entries, most frequent first, and says how many were left out. commonModules looks at the newest 500 reports; " +
        "basedOnReports says how many it used. Messages are in the player's language, so one crash can show several " +
        "texts: do not read different messages as different crashes. Heavier than get_fingerprint_summary; call it for " +
        "one group at a time.")]
    public async Task<string> GetFingerprintBreakdown(
        [Description("The fingerprint (crash signature) to break down.")] string fingerprint,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (string.IsNullOrWhiteSpace(fingerprint)) return Error("fingerprint is required.");

        var result = await queryDispatcher.QueryAsync(new GetFingerprintBreakdownQuery(fingerprint.Trim()), ct);
        return result.IsSuccess ? Serialize(result.Value) : Error(result.Error.Message);
    }

    [McpServerTool(Name = "resolve_fingerprint"), Description(
        "Sets your own triage status (and optional comment) for a crash fingerprint group. Status is one of: " +
        Statuses + ". No-op if the group is not visible to you. For many fingerprints use resolve_fingerprints.")]
    public async Task<string> ResolveFingerprint(
        [Description("The fingerprint (crash signature) to resolve.")] string fingerprint,
        [Description("New status: " + Statuses + ".")] string status,
        [Description("Optional triage comment.")] string? comment = null,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (string.IsNullOrWhiteSpace(fingerprint)) return Error("fingerprint is required.");
        if (!Enum.TryParse<CrashReportFingerprintStatus>(status, ignoreCase: true, out var parsed))
            return Error(UnknownStatus);

        var result = await commandDispatcher.SendAsync(new ResolveCrashReportGroupCommand(fingerprint, parsed, comment), ct);
        return result.IsSuccess
            ? Serialize(new { ok = true, fingerprint, status = parsed.ToString() })
            : Error(result.Error?.Message);
    }

    [McpServerTool(Name = "resolve_fingerprints"), Description(
        "Sets your own triage status, and the same optional comment, on up to 200 crash fingerprint groups in one call. " +
        "Each group is checked as resolve_fingerprint checks one: you need to be able to see it. Result: " +
        "{\"status\", \"resolved\": number set, \"failed\": number not set, \"items\": [...]}, one item per distinct " +
        "fingerprint in the order given: {\"fingerprint\", \"ok\": true} when the status was set, or {\"fingerprint\", " +
        "\"ok\": false, \"error\"} when the group is not visible to you or the value is not a well-formed fingerprint. " +
        "Failed items do not stop the others. The comment replaces any earlier comment of yours on each group; an " +
        "omitted comment clears it, as resolve_fingerprint does.")]
    public async Task<string> ResolveFingerprints(
        [Description("The fingerprints to resolve, 1-200. A fingerprint is 1 to 32 letters and digits, as the other tools return it.")] string[] fingerprints,
        [Description("New status for every listed group: " + Statuses + ".")] string status,
        [Description("Optional triage comment for every listed group, at most 4000 characters.")] string? comment = null,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (ValidateBatch(fingerprints) is { } batchError) return Error(batchError);
        if (!Enum.TryParse<CrashReportFingerprintStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            return Error(UnknownStatus);

        var distinct = fingerprints.Select(x => x?.Trim() ?? string.Empty).Distinct(StringComparer.Ordinal).ToArray();
        var result = await commandDispatcher.SendAsync(new ResolveCrashReportGroupsCommand(distinct, parsed, comment), ct);
        if (result.IsFailure || result.Value is null) return Error(result.Error?.Message);

        var items = result.Value.Items.Select(x => x.Ok
            ? (object) new { fingerprint = x.Fingerprint, ok = true }
            : new { fingerprint = x.Fingerprint, ok = false, error = x.Error });
        return Serialize(new
        {
            status = parsed.ToString(),
            resolved = result.Value.Items.Count(x => x.Ok),
            failed = result.Value.Items.Count(x => !x.Ok),
            items,
        });
    }

    [McpServerTool(Name = "search_crash_reports"), Description(
        "Searches individual crash reports visible to you, newest first, with optional filters. Use this to drill " +
        "into the reports behind a fingerprint or to find crashes for a specific module/version or game version. " +
        "Returns full report rows (game version, involved modules + versions, exception, fingerprint, status, url, " +
        "createdAt = upload time in UTC). report_id is the way from a report.butr.link id to the site's group: read the " +
        "fingerprint from the returned row and pass it to get_fingerprint_summary or resolve_fingerprint. All filters " +
        "combine with AND. The result is a JSON array of rows; with include_total=true it is instead " +
        "{\"items\": [rows], \"total\": matching reports over all pages, \"page\", \"pageSize\", \"totalPages\"}.")]
    public async Task<string> SearchCrashReports(
        [Description("Filter by exact game version, e.g. v1.2.9.")] string? game_version = null,
        [Description("Filter to reports involving this module, either a bare module id (RTSCamera) or a module at an exact version (RTSCamera@v1.0.0).")] string? module = null,
        [Description("Filter to a single crash fingerprint.")] string? fingerprint = null,
        [Description("Case-insensitive substring match on the exception text.")] string? exception_contains = null,
        [Description("A crash report's public id, e.g. A14940, or its full URL (https://report.butr.link/A14940). Case-insensitive.")] string? report_id = null,
        [Description("1-based page number (default 1).")] int page = 1,
        [Description("Page size (default 20, min 5).")] int page_size = 20,
        [Description("Optional: only reports uploaded at or after this time (inclusive), " + TimeFormat + ".")] string? created_from = null,
        [Description("Optional: only reports uploaded before this time (exclusive), " + TimeFormat + ". Must be after created_from.")] string? created_to = null,
        [Description("Optional, default false: return {items, total, page, pageSize, totalPages} instead of a bare array, so you know how many reports match.")] bool include_total = false,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (!TryParseRange(created_from, "created_from", created_to, "created_to", out var from, out var to, out var rangeError))
            return Error(rangeError);

        // The Sieve filter string mirrors the crash grid's (frontend buildCrashSieve).
        var terms = new List<string>();
        if (!string.IsNullOrWhiteSpace(module)) terms.Add($"Module@={Escape(module)}");
        if (!string.IsNullOrWhiteSpace(game_version)) terms.Add($"GameVersion=={Escape(game_version)}");
        if (!string.IsNullOrWhiteSpace(fingerprint)) terms.Add($"Fingerprint=={Escape(fingerprint)}");
        if (!string.IsNullOrWhiteSpace(exception_contains)) terms.Add($"Exception@=*{Escape(exception_contains)}");
        if (!string.IsNullOrWhiteSpace(report_id)) terms.Add($"ReportId=={Escape(report_id.Trim())}");

        var filters = terms.Count > 0 ? string.Join(",", terms) : null;
        var pageNumber = (uint) Math.Max(1, page);
        var pageSize = (uint) Math.Clamp(page_size, 1, 200);
        var result = from is null && to is null
            ? await queryDispatcher.QueryAsync(new GetCrashReportsPaginatedQuery { Filters = filters, Sorts = "-CreatedAt", Page = pageNumber, PageSize = pageSize }, ct)
            : await queryDispatcher.QueryAsync(new GetCrashReportsCreatedBetweenQuery
            {
                Filters = filters,
                Sorts = "-CreatedAt",
                Page = pageNumber,
                PageSize = pageSize,
                CreatedFrom = from,
                CreatedTo = to,
            }, ct);
        if (result.IsFailure) return Error(result.Error?.Message);

        return include_total ? Serialize(WithTotal(result.Value)) : Serialize(result.Value?.Items);
    }

    [McpServerTool(Name = "find_mods_for_module"), Description(
        "Lists the mods linked to a module id, across Nexus Mods, Steam Workshop and GitHub, with at most 20 mods and " +
        "the total. Each mod has its provider, the provider's mod id, its page URL, its listing name when known, the " +
        "link type and when it was linked. ByStaff links are confirmed by staff and come first, then the oldest link. " +
        "ByUnverifiedFileExposure means an uploaded file of this mod contains a module with this id: it can be a repack " +
        "or a bundle, so it is a candidate, not proof of authorship. An unlinked module returns an empty list.")]
    public async Task<string> FindModsForModule(
        [Description("One exact module id, e.g. RTSCamera.")] string module_id,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (string.IsNullOrWhiteSpace(module_id) || !ModuleId.TryFrom(module_id.Trim(), out var moduleId))
            return Error("module_id must be a module id, e.g. RTSCamera.");

        var result = await queryDispatcher.QueryAsync(new GetModsForModuleQuery(moduleId), ct);
        return result.IsSuccess ? Serialize(result.Value) : Error(result.Error?.Message);
    }

    private const string NotVisible = ResolveCrashReportGroupsCommand.NotVisible;

    private static object WithTotal<T>(Paging<T>? paging) => new
    {
        items = paging?.Items ?? [],
        total = paging?.Metadata.TotalCount ?? 0,
        page = paging?.Metadata.CurrentPage ?? 1,
        pageSize = paging?.Metadata.PageSize ?? 0,
        totalPages = paging?.Metadata.TotalPages ?? 0,
    };

    private static string? ValidateBatch(string[]? fingerprints) => fingerprints switch
    {
        null or { Length: 0 } => $"fingerprints is required: give a list of 1 to {MaxBatch} fingerprints.",
        { Length: > MaxBatch } => $"fingerprints holds {fingerprints.Length} values; give at most {MaxBatch} per call and split the rest into further calls.",
        _ => null,
    };

    // Sieve splits filter terms on unescaped commas and values on unescaped pipes, so both are escaped in user-supplied values.
    private static string Escape(string value) => value.Replace(",", "\\,").Replace("|", "\\|");

    internal static bool TryParseTime(string? value, string name, out Instant? instant, out string? error)
    {
        instant = null;
        error = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var text = value.Trim();
        if (OffsetDateTimePattern.ExtendedIso.Parse(text) is { Success: true } withZone)
            instant = withZone.Value.ToInstant();
        else if (LocalDatePattern.Iso.Parse(text) is { Success: true } date)
            instant = date.Value.AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();
        else
            error = $"{name} '{text}' is not a time. Use {TimeFormat}.";
        return error is null;
    }

    private static bool TryParseRange(string? fromValue, string fromName, string? toValue, string toName, out Instant? from, out Instant? to, out string? error)
    {
        to = null;
        if (!TryParseTime(fromValue, fromName, out from, out error) || !TryParseTime(toValue, toName, out to, out error))
            return false;
        if (from is { } f && to is { } t && t <= f)
        {
            error = $"{toName} must be after {fromName}: the range is {fromName} inclusive to {toName} exclusive.";
            return false;
        }
        return true;
    }

    private string? RequireTenant() =>
        tenantContextAccessor.Current == TenantId.None || tenantContextAccessor.Current == TenantId.Error
            ? Error("Set the Tenant header to select a tenant (e.g. 1 = Bannerlord).")
            : null;

    private string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);

    private string Error(string? message) => JsonSerializer.Serialize(new { error = message ?? "Request failed." }, Json);
}
