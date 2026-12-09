using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportViews;

internal sealed class GetCrashReportViewsQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetCrashReportViewsQuery, List<CrashReportSavedViewModel>>
{
    public async ValueTask<Result<List<CrashReportSavedViewModel>?>> Handle(GetCrashReportViewsQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var views = await unitOfRead.Query<CrashReportSavedViewEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new CrashReportSavedViewModel
            {
                ViewId = x.ViewId,
                Name = x.Name,
                Payload = x.Payload,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
            })
            .ToListAsync(ct);

        return views;
    }
}