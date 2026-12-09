using BUTR.Site.NexusMods.Application.AppUser;
using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.EntityFrameworkCore;

using NodaTime;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetManualLinksPaginated;

internal sealed class GetManualLinksPaginatedQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetManualLinksPaginatedQuery, ManualLinkModel>
{
    public async ValueTask<Result<Paging<ManualLinkModel>?>> Handle(GetManualLinksPaginatedQuery query, CancellationToken ct)
    {
        var startTime = Stopwatch.GetTimestamp();

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var userMods = await unitOfRead.Query<AppUserLinkedModEntity>()
            .Select(x => new { x.UserId, x.ModId, x.LinkType, x.CreatedBy, x.CreatedAt, ModName = (string) x.Mod.Name, ModDisplayId = (long) x.Mod.DisplayId }).ToListAsync(ct);
        var userModules = await unitOfRead.Query<AppUserLinkedModuleEntity>()
            .Select(x => new { x.UserId, x.ModuleId, x.LinkType, x.CreatedBy, x.CreatedAt }).ToListAsync(ct);
        var modModules = await unitOfRead.Query<ModLinkedModuleEntity>()
            .Where(x => x.LinkType == ModToModuleLinkType.ByStaff)
            .Select(x => new { x.ModProviderType, x.ModId, x.ModuleId, x.CreatedBy, x.CreatedAt, ListingName = (string) x.Listing.Name }).ToListAsync(ct);

        var userModIntegrations = (await unitOfRead.Query<IntegrationLinkedListingEntity>()
                .Where(x => x.LinkType == AppUserToModLinkType.ByStaff && x.Listing.ModId != null)
                .Select(x => new
                {
                    x.IntegrationType,
                    SiteUserId = x.Integration.UserId,
                    ModId = x.Listing.ModId!.Value,
                    x.CreatedBy,
                    x.CreatedAt,
                    ModName = (string) x.Listing.Mod!.Name,
                    ModDisplayId = (long) x.Listing.Mod!.DisplayId,
                }).ToListAsync(ct))
            .GroupBy(x => new { x.SiteUserId, x.ModId, x.IntegrationType })
            .Select(g => g.OrderBy(y => y.CreatedAt ?? Instant.MinValue).First())
            .ToList();

        var userIds = userMods.Select(x => x.UserId)
            .Concat(userModules.Select(x => x.UserId))
            .Concat(userModIntegrations.Select(x => x.SiteUserId))
            .Concat(userMods.Where(x => x.CreatedBy is not null).Select(x => x.CreatedBy!.Value))
            .Concat(userModules.Where(x => x.CreatedBy is not null).Select(x => x.CreatedBy!.Value))
            .Concat(modModules.Where(x => x.CreatedBy is not null).Select(x => x.CreatedBy!.Value))
            .Concat(userModIntegrations.Where(x => x.CreatedBy is not null).Select(x => x.CreatedBy!.Value))
            .Distinct().ToList();

        var usernames = userIds.Count == 0
            ? new Dictionary<AppUserId, string?>()
            : (await unitOfRead.Query<AppUserEntity>()
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Username })
                .ToListAsync(ct)).ToDictionary(u => u.Id, u => u.Username);
        var directory = await UserIdentityDirectory.LoadAsync(unitOfRead, userIds, ct);

        string? UserName(AppUserId id) =>
            usernames.GetValueOrDefault(id) is { Length: > 0 } name ? name : directory.GetValueOrDefault(id)?.DisplayName;
        string? ByName(AppUserId? id) => id is { } uid ? UserName(uid) : null;
        static string ModDisplay(string name, long displayId) =>
            string.IsNullOrWhiteSpace(name) ? $"M-{displayId}" : name;

        var all = new List<ManualLinkModel>(userMods.Count + userModules.Count + modModules.Count + userModIntegrations.Count);
        all.AddRange(userMods.Select(x => new ManualLinkModel
        {
            Type = ManualLinkKind.UserMod,
            From = x.UserId.Value.ToString(),
            To = x.ModId.Value.ToString(),
            Kind = x.LinkType.ToString(),
            By = x.CreatedBy,
            Date = x.CreatedAt,
            FromName = UserName(x.UserId),
            ToName = ModDisplay(x.ModName, x.ModDisplayId),
            ByName = ByName(x.CreatedBy),
        }));
        all.AddRange(userModIntegrations.Select(x => new ManualLinkModel
        {
            Type = ManualLinkKind.UserMod,
            From = x.SiteUserId.Value.ToString(),
            To = x.ModId.Value.ToString(),
            Provider = x.IntegrationType.ToString(),
            Kind = AppUserToModLinkType.ByStaff.ToString(),
            By = x.CreatedBy,
            Date = x.CreatedAt,
            FromName = UserName(x.SiteUserId),
            ToName = ModDisplay(x.ModName, x.ModDisplayId),
            ByName = ByName(x.CreatedBy),
        }));
        all.AddRange(userModules.Select(x => new ManualLinkModel
        {
            Type = ManualLinkKind.UserModule,
            From = x.UserId.Value.ToString(),
            To = (string) x.ModuleId,
            Kind = x.LinkType.ToString(),
            By = x.CreatedBy,
            Date = x.CreatedAt,
            FromName = UserName(x.UserId),
            ByName = ByName(x.CreatedBy),
        }));
        all.AddRange(modModules.Select(x => new ManualLinkModel
        {
            Type = ManualLinkKind.ModModule,
            From = (string) x.ModId,
            To = (string) x.ModuleId,
            Provider = x.ModProviderType.ToString(),
            Kind = "ByStaff",
            By = x.CreatedBy,
            Date = x.CreatedAt,
            FromName = string.IsNullOrWhiteSpace(x.ListingName) ? null : x.ListingName,
            ByName = ByName(x.CreatedBy),
        }));

        var ordered = all.OrderByDescending(x => x.Date ?? Instant.MinValue).ToList();

        return ordered.ToPaging(query, startTime);
    }
}