using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetEventsSince;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Text;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetCrashTriageEvents;

internal sealed class GetCrashTriageEventsQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IOptions<EventingOptions> eventingOptions) : IAppQueryHandler<GetCrashTriageEventsQuery, CrashTriageEventsPageModel>
{
    internal sealed record ReportState(Instant UploadedAt, string Fingerprint, string[] InvolvedModuleIds, string TopModule);

    public async ValueTask<Result<CrashTriageEventsPageModel?>> Handle(GetCrashTriageEventsQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);
        var limit = Math.Clamp(query.Limit, 1, GetEventsSinceQuery.MaxLimit);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var page = await EventFeedPage.LoadAsync(unitOfRead, userId, role.IsStaff(), query.Since, query.SinceTime, limit, query.ModuleId, ct);
        if (!page.CursorFound)
            return new InvalidInputException(
                $"since_cursor {query.Since} is not an event in the feed: it was never an event id, or the event is older than the " +
                $"{eventingOptions.Value.EventRetentionDays}-day retention and was removed. Pass since_time instead to start from a point in time.");

        var reportIds = page.Events
            .Where(x => IsCrashReportEvent(x.Type))
            .Select(x => ReadCrashReportId(x.Payload))
            .OfType<CrashReportId>()
            .Distinct()
            .ToArray();

        var reports = reportIds.Length == 0
            ? new Dictionary<CrashReportId, ReportState>()
            : (await unitOfRead.Query<CrashReportSearchEntity>()
                .Where(x => reportIds.Contains(x.Id))
                .Select(x => new { x.Id, x.CreatedAt, x.Fingerprint, x.InvolvedModuleIds, x.TopInvolvedModuleId })
                .ToListAsync(ct))
            .ToDictionary(x => x.Id, x => new ReportState(x.CreatedAt, x.Fingerprint, x.InvolvedModuleIds, x.TopInvolvedModuleId));

        var fingerprints = reports.Values.Select(x => x.Fingerprint).Where(x => x.Length > 0).Distinct().ToArray();
        var statuses = fingerprints.Length == 0
            ? new Dictionary<string, CrashReportFingerprintStatus>()
            : (await unitOfRead.Query<CrashReportFingerprintEntity>()
                .Where(x => x.UserId == userId && fingerprints.Contains(x.Fingerprint))
                .Select(x => new { x.Fingerprint, x.Status })
                .ToListAsync(ct))
            .ToDictionary(x => x.Fingerprint, x => x.Status);

        var events = page.Events.Select(x => new EventModel
        {
            Id = x.EventId,
            Type = x.Type,
            Tenant = x.TenantId,
            OccurredAt = x.OccurredAt,
            Data = IsCrashReportEvent(x.Type) ? Enrich(x.Payload, x.OccurredAt, reports, statuses) : JsonSerializer.Deserialize<JsonElement>(x.Payload),
        }).ToList();

        return new CrashTriageEventsPageModel
        {
            Events = events,
            NextCursor = page.HasMore ? events[^1].Id : null,
            Cursor = events.Count > 0 ? events[^1].Id : query.Since,
            HasMore = page.HasMore,
        };
    }

    private static bool IsCrashReportEvent(string type) => type is KnownEventTypes.CrashReportCreated or KnownEventTypes.CrashReportFingerprintNew;

    // The payload is written by CrashReportEventLogEventHandler with CrashReportEventData's member names.
    private static CrashReportId? ReadCrashReportId(string payload) =>
        JsonNode.Parse(payload)?[nameof(CrashReportEventData.CrashReportId)]?.GetValue<string>() is { } raw && Guid.TryParse(raw, out var id)
            ? CrashReportId.From(id)
            : null;

    /// <summary>
    /// Adds the report's state and the caller's status to a stored payload. The stored fingerprint is the one at ingest;
    /// a later key change leaves it stale, so the status is read by the report's current fingerprint. A report that was
    /// deleted since leaves every added member null.
    /// </summary>
    internal static JsonElement Enrich(
        string payload, Instant occurredAt,
        IReadOnlyDictionary<CrashReportId, ReportState> reports,
        IReadOnlyDictionary<string, CrashReportFingerprintStatus> statuses)
    {
        var data = JsonNode.Parse(payload)?.AsObject() ?? new JsonObject();
        var report = ReadCrashReportId(payload) is { } id && reports.TryGetValue(id, out var state) ? state : null;
        var fingerprint = report is { Fingerprint.Length: > 0 } ? report.Fingerprint : null;

        data["UploadedAt"] = report is null ? null : InstantPattern.ExtendedIso.Format(report.UploadedAt);
        data["CurrentFingerprint"] = fingerprint;
        data["FingerprintStatus"] = fingerprint is null
            ? null
            : statuses.GetValueOrDefault(fingerprint, CrashReportFingerprintStatus.Unresolved).ToString();
        data["InvolvedModuleIds"] = report is null ? null : new JsonArray(report.InvolvedModuleIds.Select(x => (JsonNode?) JsonValue.Create(x)).ToArray());
        data["TopModule"] = report?.TopModule;
        data["IsBackfill"] = report is null ? null : occurredAt - report.UploadedAt > GetCrashTriageEventsQuery.BackfillThreshold;

        return JsonSerializer.Deserialize<JsonElement>(data.ToJsonString());
    }
}
