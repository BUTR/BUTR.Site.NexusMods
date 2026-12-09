using BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroup;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetFingerprintBreakdown;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetEventsSince;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsForModule;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.Extensions.Options;

using ModelContextProtocol.Server;

using System;
using System.Collections.Generic;
using System.ComponentModel;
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
    private JsonSerializerOptions Json => jsonOptions.Value;

    [McpServerTool(Name = "list_new_crash_reports"), Description(
        "Lists crash-report events after a cursor, oldest first. Omit since_cursor to start from the beginning. " +
        "Persist the returned nextCursor and pass it back next call; an empty list means you are caught up. " +
        "Each event's data includes the fingerprint — the same fingerprint may appear more than once, so dedupe " +
        "by fingerprint when triaging per signature.")]
    public async Task<string> ListNewCrashReports(
        [Description("Opaque cursor from a previous call's nextCursor. Omit to start from the beginning.")] string? since_cursor = null,
        [Description("Max events to return (1-200, default 100).")] int? limit = null,
        [Description("Optional: only events involving this module id, e.g. RTSCamera.")] string? module_id = null,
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

        var query = new GetEventsSinceQuery(since, limit ?? GetEventsSinceQuery.DefaultLimit, string.IsNullOrWhiteSpace(module_id) ? null : module_id);
        var result = await queryDispatcher.QueryAsync(query, ct);
        return result.IsSuccess ? Serialize(result.Value) : Error(result.Error?.Message);
    }

    [McpServerTool(Name = "list_fingerprints"), Description(
        "Lists crash fingerprint groups (collapsed by signature) visible to you, newest activity first, optionally " +
        "filtered by triage status. Each row has the fingerprint, exception type, top module, report count, latest " +
        "occurrence and current status.")]
    public async Task<string> ListFingerprints(
        [Description("Optional status filter: Unresolved, NotMyFault, Known, Duplicate, CannotReproduce, Fixed.")] string? status = null,
        [Description("1-based page number (default 1).")] int page = 1,
        [Description("Page size (default 20).")] int page_size = 20,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;

        string? filters = null;
        if (!string.IsNullOrEmpty(status))
        {
            if (!Enum.TryParse<CrashReportFingerprintStatus>(status, ignoreCase: true, out var parsed))
                return Error("Unknown status. Use one of: Unresolved, NotMyFault, Known, Duplicate, CannotReproduce, Fixed.");
            filters = $"Status=={parsed}";
        }

        var query = new GetCrashReportsGroupedQuery
        {
            Filters = filters,
            Sorts = "-Latest",
            Page = (uint) Math.Max(1, page),
            PageSize = (uint) Math.Clamp(page_size, 1, 200),
        };
        var result = await queryDispatcher.QueryAsync(query, ct);
        return result.IsSuccess ? Serialize(result.Value?.Items) : Error(result.Error?.Message);
    }

    [McpServerTool(Name = "get_fingerprint_summary"), Description(
        "Returns the summary for a single crash fingerprint group: exception type, top module, report count, latest " +
        "occurrence and current triage status.")]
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
        return group is null ? Error("No such fingerprint is visible to you.") : Serialize(group);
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
        "Unresolved, NotMyFault, Known, Duplicate, CannotReproduce, Fixed. No-op if the group is not visible to you.")]
    public async Task<string> ResolveFingerprint(
        [Description("The fingerprint (crash signature) to resolve.")] string fingerprint,
        [Description("New status: Unresolved, NotMyFault, Known, Duplicate, CannotReproduce, Fixed.")] string status,
        [Description("Optional triage comment.")] string? comment = null,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;
        if (string.IsNullOrWhiteSpace(fingerprint)) return Error("fingerprint is required.");
        if (!Enum.TryParse<CrashReportFingerprintStatus>(status, ignoreCase: true, out var parsed))
            return Error("Unknown status. Use one of: Unresolved, NotMyFault, Known, Duplicate, CannotReproduce, Fixed.");

        var result = await commandDispatcher.SendAsync(new ResolveCrashReportGroupCommand(fingerprint, parsed, comment), ct);
        return result.IsSuccess
            ? Serialize(new { ok = true, fingerprint, status = parsed.ToString() })
            : Error(result.Error?.Message);
    }

    [McpServerTool(Name = "search_crash_reports"), Description(
        "Searches individual crash reports visible to you, newest first, with optional filters. Use this to drill " +
        "into the reports behind a fingerprint or to find crashes for a specific module/version or game version. " +
        "Returns full report rows (game version, involved modules + versions, exception, fingerprint, status, url). " +
        "report_id is the way from a report.butr.link id to the site's group: read the fingerprint from the returned row " +
        "and pass it to get_fingerprint_summary or resolve_fingerprint.")]
    public async Task<string> SearchCrashReports(
        [Description("Filter by exact game version, e.g. v1.2.9.")] string? game_version = null,
        [Description("Filter to reports involving this module, either a bare module id (RTSCamera) or a module at an exact version (RTSCamera@v1.0.0).")] string? module = null,
        [Description("Filter to a single crash fingerprint.")] string? fingerprint = null,
        [Description("Case-insensitive substring match on the exception text.")] string? exception_contains = null,
        [Description("A crash report's public id, e.g. A14940, or its full URL (https://report.butr.link/A14940). Case-insensitive.")] string? report_id = null,
        [Description("1-based page number (default 1).")] int page = 1,
        [Description("Page size (default 20, min 5).")] int page_size = 20,
        CancellationToken ct = default)
    {
        if (RequireTenant() is { } error) return error;

        // The Sieve filter string mirrors the crash grid's (frontend buildCrashSieve).
        var terms = new List<string>();
        if (!string.IsNullOrWhiteSpace(module)) terms.Add($"Module@={Escape(module)}");
        if (!string.IsNullOrWhiteSpace(game_version)) terms.Add($"GameVersion=={Escape(game_version)}");
        if (!string.IsNullOrWhiteSpace(fingerprint)) terms.Add($"Fingerprint=={Escape(fingerprint)}");
        if (!string.IsNullOrWhiteSpace(exception_contains)) terms.Add($"Exception@=*{Escape(exception_contains)}");
        if (!string.IsNullOrWhiteSpace(report_id)) terms.Add($"ReportId=={Escape(report_id.Trim())}");

        var query = new GetCrashReportsPaginatedQuery
        {
            Filters = terms.Count > 0 ? string.Join(",", terms) : null,
            Sorts = "-CreatedAt",
            Page = (uint) Math.Max(1, page),
            PageSize = (uint) Math.Clamp(page_size, 1, 200),
        };
        var result = await queryDispatcher.QueryAsync(query, ct);
        return result.IsSuccess ? Serialize(result.Value?.Items) : Error(result.Error?.Message);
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

    // Sieve splits filter terms on unescaped commas and values on unescaped pipes, so both are escaped in user-supplied values.
    private static string Escape(string value) => value.Replace(",", "\\,").Replace("|", "\\|");

    private string? RequireTenant() =>
        tenantContextAccessor.Current == TenantId.None || tenantContextAccessor.Current == TenantId.Error
            ? Error("Set the Tenant header to select a tenant (e.g. 1 = Bannerlord).")
            : null;

    private string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);

    private string Error(string? message) => JsonSerializer.Serialize(new { error = message ?? "Request failed." }, Json);
}