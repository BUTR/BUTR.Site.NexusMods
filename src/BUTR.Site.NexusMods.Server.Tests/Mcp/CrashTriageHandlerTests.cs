using BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroups;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPagingStream;
using BUTR.Site.NexusMods.Application.Eventing;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetCrashTriageEvents;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetOwnModules;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using NodaTime;

using Npgsql;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Tests.Mcp;

/// <summary>
/// The new triage handlers against an in-memory unit of work: visibility, the event feed's cursor and enrichment, and
/// the batch resolve. The grouped range query carries a window function that only runs in SQL, so it is checked on its
/// generated SQL instead.
/// </summary>
public sealed class CrashTriageHandlerTests : IDisposable
{
    private static readonly TenantId Tenant = TenantId.Bannerlord;
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 10, 12, 0);
    private static readonly AppUserId Me = AppUserId.From(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly AppUserId Someone = AppUserId.From(Guid.Parse("22222222-2222-2222-2222-222222222222"));

    private readonly InMemoryStore _db = new();

    private ServiceProvider? _efProvider;
    private IServiceScope? _efScope;
    private AppDbContextRead? _efContext;

    public CrashTriageHandlerTests()
    {
        // Me maintains MyMod; Someone maintains OtherMod.
        _db.Table<AppUserLinkedModuleEntity>().Add(AppUserLinkedModuleEntity.Create(Tenant, Me, ModuleId.From("MyMod"), AppUserToModuleLinkType.ByStaff));
        _db.Table<AppUserLinkedModuleEntity>().Add(AppUserLinkedModuleEntity.Create(Tenant, Someone, ModuleId.From("OtherMod"), AppUserToModuleLinkType.ByStaff));
        _db.Table<AppUserEntity>().Add(AppUserEntity.Create(Me));
    }

    public void Dispose()
    {
        _efContext?.Dispose();
        _efScope?.Dispose();
        _efProvider?.Dispose();
    }

    private static ICurrentUserService User(AppUserId userId, ApplicationRole? role = null)
    {
        var user = new Mock<ICurrentUserService>();
        user.SetupGet(x => x.UserId).Returns(userId);
        user.SetupGet(x => x.Roles).Returns(role is { } r ? new Dictionary<TenantId, ApplicationRole> { [Tenant] = r } : new Dictionary<TenantId, ApplicationRole>());
        return user.Object;
    }

    private static ITenantContextAccessor TenantAccessor()
    {
        var accessor = new Mock<ITenantContextAccessor>();
        accessor.SetupGet(x => x.Current).Returns(Tenant);
        return accessor.Object;
    }

    private static CrashReportSearchEntity Report(Guid id, string fingerprint, string moduleId, Instant uploadedAt) => new()
    {
        Id = CrashReportId.From(id),
        TenantId = Tenant,
        Version = CrashReportVersion.From(14),
        GameVersion = GameVersion.From("v1.2.9"),
        LastExceptionTypeId = ExceptionTypeId.From("System.NullReferenceException"),
        Exception = "System.NullReferenceException: Object reference not set",
        Fingerprint = fingerprint,
        TopInvolvedModuleId = moduleId,
        FixedIn = null,
        Url = CrashReportUrl.From(new Uri($"https://report.butr.link/{id:N}")),
        CreatedAt = uploadedAt,
        ModuleIds = new[] { "Native", moduleId },
        ModPairs = Array.Empty<string>(),
        InvolvedModuleIds = new[] { moduleId },
        InvolvedModuleVersions = new[] { "v1.0.0" },
        InvolvedModuleVersionPairs = new[] { $"{moduleId}@v1.0.0" },
    };

    private EventLogEntity Event(Guid reportId, string payloadFingerprint, string moduleId, Instant occurredAt)
    {
        var payload = JsonSerializer.Serialize(
            new CrashReportEventData(reportId, payloadFingerprint, "v1.2.9", "System.NullReferenceException", $"https://report.butr.link/{reportId:N}"),
            SerializerContext.Default.CrashReportEventData);
        var evt = EventLogEntity.Create(Tenant, KnownEventTypes.CrashReportCreated, payload, new[] { "Native", moduleId }, Array.Empty<string>(), occurredAt);
        _db.Table<EventLogEntity>().Add(evt);
        return evt;
    }

    private GetCrashTriageEventsQueryHandler EventsHandler(AppUserId userId) =>
        new(TenantAccessor(), User(userId), _db.Factory(), Microsoft.Extensions.Options.Options.Create(new EventingOptions()));

    [Fact]
    public async Task Events_UnknownCursor_IsAnErrorNotARestart()
    {
        Event(Guid.NewGuid(), "FP1", "MyMod", Now);

        var result = await EventsHandler(Me).Handle(new GetCrashTriageEventsQuery(Since: EventId.From(Guid.CreateVersion7())), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("is not an event in the feed", result.Error!.Message);
        Assert.Contains("since_time", result.Error!.Message);
    }

    [Fact]
    public async Task Events_SinceTimeAlone_StartsAtThatTimeInclusive()
    {
        Event(Guid.NewGuid(), "FP1", "MyMod", Now - Duration.FromHours(2));
        var atStart = Event(Guid.NewGuid(), "FP2", "MyMod", Now - Duration.FromHours(1));
        var later = Event(Guid.NewGuid(), "FP3", "MyMod", Now);

        var result = await EventsHandler(Me).Handle(new GetCrashTriageEventsQuery(SinceTime: Now - Duration.FromHours(1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { atStart.EventId, later.EventId }, result.Value!.Events.Select(x => x.Id));
        Assert.False(result.Value.HasMore);
        Assert.Null(result.Value.NextCursor);
        Assert.Equal(later.EventId, result.Value.Cursor);
    }

    [Fact]
    public async Task Events_CaughtUp_ReturnsTheCursorPassedIn()
    {
        var last = Event(Guid.NewGuid(), "FP1", "MyMod", Now);

        var result = await EventsHandler(Me).Handle(new GetCrashTriageEventsQuery(Since: last.EventId), CancellationToken.None);

        Assert.Empty(result.Value!.Events);
        Assert.False(result.Value.HasMore);
        Assert.Equal(last.EventId, result.Value.Cursor);
    }

    [Fact]
    public async Task Events_MorePages_SetsHasMoreAndBothCursors()
    {
        var first = Event(Guid.NewGuid(), "FP1", "MyMod", Now - Duration.FromMinutes(2));
        Event(Guid.NewGuid(), "FP2", "MyMod", Now - Duration.FromMinutes(1));

        var result = await EventsHandler(Me).Handle(new GetCrashTriageEventsQuery(Limit: 1), CancellationToken.None);

        Assert.True(result.Value!.HasMore);
        Assert.Equal(first.EventId, result.Value.NextCursor);
        Assert.Equal(first.EventId, result.Value.Cursor);
    }

    [Fact]
    public async Task Events_NonStaff_SinceTime_DoesNotShowAnotherAccountsReports()
    {
        var mine = Event(Guid.NewGuid(), "FP1", "MyMod", Now);
        Event(Guid.NewGuid(), "FP2", "OtherMod", Now);

        var result = await EventsHandler(Me).Handle(new GetCrashTriageEventsQuery(SinceTime: Now - Duration.FromDays(1)), CancellationToken.None);

        Assert.Equal(new[] { mine.EventId }, result.Value!.Events.Select(x => x.Id));
    }

    [Fact]
    public async Task Events_Data_CarriesUploadTimeCurrentStatusModulesAndBackfill()
    {
        var freshId = Guid.NewGuid();
        var oldId = Guid.NewGuid();
        var goneId = Guid.NewGuid();
        // The payload fingerprint went stale when the key changed; the status is set on the current one.
        _db.Table<CrashReportSearchEntity>().Add(Report(freshId, "CURRENT1", "MyMod", Now - Duration.FromMinutes(40)));
        _db.Table<CrashReportSearchEntity>().Add(Report(oldId, "CURRENT2", "MyMod", Now - Duration.FromDays(200)));
        _db.Table<CrashReportFingerprintEntity>().Add(CrashReportFingerprintEntity.Create(Tenant, "CURRENT1", CrashReportFingerprintStatus.Fixed, "", Me, Now));
        _db.Table<CrashReportFingerprintEntity>().Add(CrashReportFingerprintEntity.Create(Tenant, "CURRENT2", CrashReportFingerprintStatus.Known, "", Someone, Now));
        Event(freshId, "STALE1", "MyMod", Now);
        Event(oldId, "STALE2", "MyMod", Now);
        Event(goneId, "GONE", "MyMod", Now);

        var result = await EventsHandler(Me).Handle(new GetCrashTriageEventsQuery(), CancellationToken.None);

        var data = result.Value!.Events.Select(x => x.Data).ToDictionary(x => x.GetProperty("CrashReportId").GetString()!);
        var fresh = data[freshId.ToString()];
        Assert.Equal("STALE1", fresh.GetProperty("Fingerprint").GetString());
        Assert.Equal("CURRENT1", fresh.GetProperty("CurrentFingerprint").GetString());
        Assert.Equal("Fixed", fresh.GetProperty("FingerprintStatus").GetString());
        Assert.Equal("2026-12-10T11:20:00Z", fresh.GetProperty("UploadedAt").GetString());
        Assert.Equal("MyMod", fresh.GetProperty("TopModule").GetString());
        Assert.Equal("MyMod", fresh.GetProperty("InvolvedModuleIds")[0].GetString());
        Assert.False(fresh.GetProperty("IsBackfill").GetBoolean());

        var old = data[oldId.ToString()];
        // Another account's status is not the caller's.
        Assert.Equal("Unresolved", old.GetProperty("FingerprintStatus").GetString());
        Assert.True(old.GetProperty("IsBackfill").GetBoolean());

        var gone = data[goneId.ToString()];
        Assert.Equal(JsonValueKind.Null, gone.GetProperty("UploadedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, gone.GetProperty("FingerprintStatus").ValueKind);
        Assert.Equal(JsonValueKind.Null, gone.GetProperty("IsBackfill").ValueKind);
    }

    [Fact]
    public async Task SearchCreatedBetween_NonStaff_ShowsOnlyOwnReportsInRange()
    {
        var mineInRange = Guid.NewGuid();
        _db.Table<CrashReportSearchEntity>().Add(Report(mineInRange, "FP1", "MyMod", Now - Duration.FromDays(1)));
        _db.Table<CrashReportSearchEntity>().Add(Report(Guid.NewGuid(), "FP2", "MyMod", Now - Duration.FromDays(30)));
        _db.Table<CrashReportSearchEntity>().Add(Report(Guid.NewGuid(), "FP3", "OtherMod", Now - Duration.FromDays(1)));
        // The per-user joins are matched for the visible row, so the in-memory projection does not read through a null.
        _db.Table<AppUserCrashReportFeedbackEntity>().Add(AppUserCrashReportFeedbackEntity.Create(Tenant, Me, CrashReportId.From(mineInRange), CrashReportStatus.New, ""));
        _db.Table<CrashReportFingerprintEntity>().Add(CrashReportFingerprintEntity.Create(Tenant, "FP1", CrashReportFingerprintStatus.Unresolved, "", Me, Now));
        _db.Table<CrashReportToMetadataEntity>().Add(Metadata(mineInRange));

        var handler = new GetCrashReportsPaginatedQueryHandler(TenantAccessor(), User(Me), _db.Factory());
        var result = await handler.Handle(new GetCrashReportsCreatedBetweenQuery
        {
            Filters = null,
            Sorts = "-CreatedAt",
            Page = 1,
            PageSize = 20,
            CreatedFrom = Now - Duration.FromDays(7),
            CreatedTo = Now,
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { CrashReportId.From(mineInRange) }, result.Value!.Items.Select(x => x.Id));
        Assert.Equal(1u, result.Value.Metadata.TotalCount);
    }

    [Fact]
    public void CreatedBetween_IsInclusiveFromAndExclusiveTo()
    {
        var predicate = GetCrashReportsPaginatedQueryHandler.CreatedBetween(Now - Duration.FromDays(1), Now)!.Compile();

        Assert.True(predicate(Report(Guid.NewGuid(), "A", "MyMod", Now - Duration.FromDays(1))));
        Assert.False(predicate(Report(Guid.NewGuid(), "A", "MyMod", Now)));
        Assert.Null(GetCrashReportsPaginatedQueryHandler.CreatedBetween(null, null));
    }

    [Fact]
    public void GroupsActiveBetween_CountsTheRangeUnderTheVisibilityFilterInOneQueryLevel()
    {
        var context = EfContext();
        var visible = UserModAccess.BuildCrashReportGroupVisibilityFilter(new[] { "MyMod" }, new List<string>(), Array.Empty<string>());
        var query = new GetCrashReportGroupsActiveBetweenQuery
        {
            Filters = null,
            Sorts = "-CountInRange",
            Page = 1,
            PageSize = 20,
            ActiveFrom = Now - Duration.FromDays(7),
            ActiveTo = Now,
        };

        var sql = GetCrashReportsGroupedQueryHandler.ActiveBetween(
            context.Set<CrashReportGroupSearchEntity>().Where(visible),
            context.Set<CrashReportSearchEntity>(),
            context.Set<CrashReportFingerprintEntity>(),
            Me,
            query).ToQueryString();

        // The visibility test stays on the group rollup; the range count is an inner join, so groups without a report
        // in the range drop out, and the window total is counted over the joined rows.
        Assert.Contains("c.module_ids && @", sql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN (", sql, StringComparison.Ordinal);
        Assert.Contains("GROUP BY c0.tenant, c0.fingerprint", sql, StringComparison.Ordinal);
        Assert.Contains("c0.date_of_creation >= @", sql, StringComparison.Ordinal);
        Assert.Contains("c0.date_of_creation < @", sql, StringComparison.Ordinal);
        Assert.Contains("c0.fingerprint <> ''", sql, StringComparison.Ordinal);
        Assert.Contains("count(*) OVER ()", sql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN", sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolveGroups_NonStaff_ReportsEachFingerprintAndWritesOnlyVisibleOnes()
    {
        _db.Table<CrashReportSearchEntity>().Add(Report(Guid.NewGuid(), "MINE1", "MyMod", Now));
        _db.Table<CrashReportSearchEntity>().Add(Report(Guid.NewGuid(), "THEIRS2", "OtherMod", Now));
        var handler = new ResolveCrashReportGroupsCommandHandler(TenantAccessor(), User(Me), _db.Factory(), new FixedTimeProvider(Now));

        var result = await handler.Handle(new ResolveCrashReportGroupsCommand(
            new[] { "MINE1", "THEIRS2", "UNKNOWN3", "not-a-fp" }, CrashReportFingerprintStatus.NotMyFault, "batch"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var items = result.Value!.Items;
        Assert.Equal(new[] { true, false, false, false }, items.Select(x => x.Ok));
        Assert.Equal(ResolveCrashReportGroupsCommand.NotVisible, items[1].Error);
        Assert.Equal(ResolveCrashReportGroupsCommand.NotVisible, items[2].Error);
        Assert.Equal(ResolveCrashReportGroupsCommand.NotAFingerprint, items[3].Error);

        var written = Assert.Single(_db.Upserted.OfType<CrashReportFingerprintEntity>());
        Assert.Equal("MINE1", written.Fingerprint);
        Assert.Equal(Me, written.UserId);
        Assert.Equal(CrashReportFingerprintStatus.NotMyFault, written.Status);
        Assert.Equal("batch", written.Comment);
        Assert.Equal(1, _db.Transactions);
    }

    [Fact]
    public async Task ResolveGroups_Staff_ResolvesAnyExistingGroupButNotUnknownOnes()
    {
        _db.Table<CrashReportSearchEntity>().Add(Report(Guid.NewGuid(), "THEIRS2", "OtherMod", Now));
        var handler = new ResolveCrashReportGroupsCommandHandler(TenantAccessor(), User(Me, ApplicationRole.Moderator), _db.Factory(), new FixedTimeProvider(Now));

        var result = await handler.Handle(new ResolveCrashReportGroupsCommand(new[] { "THEIRS2", "UNKNOWN3" }, CrashReportFingerprintStatus.Known, null), CancellationToken.None);

        Assert.Equal(new[] { true, false }, result.Value!.Items.Select(x => x.Ok));
        Assert.Equal("THEIRS2", Assert.Single(_db.Upserted.OfType<CrashReportFingerprintEntity>()).Fingerprint);
    }

    [Fact]
    public async Task ResolveGroups_NothingVisible_OpensNoTransaction()
    {
        _db.Table<CrashReportSearchEntity>().Add(Report(Guid.NewGuid(), "THEIRS2", "OtherMod", Now));
        var handler = new ResolveCrashReportGroupsCommandHandler(TenantAccessor(), User(Me), _db.Factory(), new FixedTimeProvider(Now));

        var result = await handler.Handle(new ResolveCrashReportGroupsCommand(new[] { "THEIRS2" }, CrashReportFingerprintStatus.Known, null), CancellationToken.None);

        Assert.False(Assert.Single(result.Value!.Items).Ok);
        Assert.Empty(_db.Upserted);
        Assert.Equal(0, _db.Transactions);
    }

    [Fact]
    public void OwnModules_GroupsModulesPerListingAndFlattensWithDirectLinks()
    {
        var model = GetOwnModulesQueryHandler.Compose(
            Tenant,
            new[]
            {
                new GetOwnModulesQueryHandler.ListingRow(ModProviderType.NexusModsMod, "2018", "ButterLib"),
                new GetOwnModulesQueryHandler.ListingRow(ModProviderType.GitHubRepository, "123", ""),
                new GetOwnModulesQueryHandler.ListingRow(ModProviderType.NexusModsMod, "2018", "ButterLib"),
            },
            new[]
            {
                new GetOwnModulesQueryHandler.LinkRow(ModProviderType.NexusModsMod, "2018", "Bannerlord.ButterLib"),
                new GetOwnModulesQueryHandler.LinkRow(ModProviderType.NexusModsMod, "2018", "Bannerlord.ButterLib"),
                new GetOwnModulesQueryHandler.LinkRow(ModProviderType.GitHubRepository, "123", "Bannerlord.Harmony"),
            },
            new[] { "Bannerlord.Harmony", "MyLooseModule" });

        Assert.Equal(2, model.Mods.Length);
        var butterLib = model.Mods[0];
        Assert.Equal("https://www.nexusmods.com/mountandblade2bannerlord/mods/2018", butterLib.Url);
        Assert.Equal(new[] { "Bannerlord.ButterLib" }, butterLib.ModuleIds);
        Assert.Null(model.Mods[1].Name);
        Assert.Null(model.Mods[1].Url);
        Assert.Equal(new[] { "Bannerlord.Harmony", "MyLooseModule" }, model.DirectModuleIds);
        Assert.Equal(new[] { "Bannerlord.ButterLib", "Bannerlord.Harmony", "MyLooseModule" }, model.ModuleIds);
    }

    [Fact]
    public async Task OwnModules_NonStaff_DoesNotListAnotherAccountsModules()
    {
        var handler = new GetOwnModulesQueryHandler(TenantAccessor(), User(Me), _db.Factory());

        var result = await handler.Handle(new GetOwnModulesQuery(), CancellationToken.None);

        Assert.Equal(new[] { "MyMod" }, result.Value!.ModuleIds);
        Assert.Empty(result.Value.Mods);
    }

    private static CrashReportToMetadataEntity Metadata(Guid id) => new()
    {
        TenantId = Tenant,
        CrashReportId = CrashReportId.From(id),
        ApplicationName = null,
        ApplicationVersion = null,
        LoaderPluginProviderName = null,
        LoaderPluginProviderVersion = null,
        LauncherType = null,
        LauncherVersion = null,
        Runtime = null,
        OperatingSystemType = null,
        OperatingSystemVersion = null,
        AdditionalData = JsonDocument.Parse("{}"),
    };

    private AppDbContextRead EfContext()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<ITenantContextAccessor>());
        services.AddSingleton<INpgsqlDataSourceProvider, FakeNpgsqlDataSourceProvider>();
        services.AddPersistence();
        _efProvider = services.BuildServiceProvider();
        _efScope = _efProvider.CreateScope();
        _efContext = _efScope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContextRead>>().CreateDbContext();
        _efContext.CurrentTenant = Tenant;
        return _efContext;
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly Instant _now;

        public FixedTimeProvider(Instant now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now.ToDateTimeOffset();
    }

    private sealed class FakeNpgsqlDataSourceProvider : INpgsqlDataSourceProvider, IDisposable
    {
        private readonly NpgsqlDataSource _dataSource = new NpgsqlDataSourceBuilder("Host=localhost;Database=test;Username=test;Password=test")
            .UseNodaTime()
            .Build();

        public NpgsqlDataSource WriteDataSource() => _dataSource;
        public NpgsqlDataSource ReadDataSource() => _dataSource;
        public void Dispose() => _dataSource.Dispose();
    }
}

/// <summary>A unit-of-work factory over in-memory tables: every entity type not filled in reads as empty.</summary>
internal sealed class InMemoryStore
{
    private readonly Dictionary<Type, object> _tables = new();

    public readonly List<object> Upserted = new();
    public int Transactions;

    public List<T> Table<T>() where T : class
    {
        if (!_tables.TryGetValue(typeof(T), out var table))
            _tables[typeof(T)] = table = new List<T>();
        return (List<T>) table;
    }

    private object Query(Type type)
    {
        var table = _tables.TryGetValue(type, out var existing) ? existing : Activator.CreateInstance(typeof(List<>).MakeGenericType(type))!;
        return Activator.CreateInstance(typeof(AsyncQueryable<>).MakeGenericType(type), table)!;
    }

    public IUnitOfWorkFactory Factory()
    {
        var factory = new Mock<IUnitOfWorkFactory>();
        factory.Setup(x => x.CreateUnitOfRead()).Returns(() => UnitOfRead());
        factory.Setup(x => x.CreateUnitOfRead(It.IsAny<TenantId>())).Returns(() => UnitOfRead());
        factory.Setup(x => x.CreateUnitOfWrite()).Returns(() => UnitOfWrite());
        factory.Setup(x => x.CreateUnitOfWrite(It.IsAny<TenantId>())).Returns(() => UnitOfWrite());
        return factory.Object;
    }

    private IUnitOfRead UnitOfRead()
    {
        var unitOfRead = new Mock<IUnitOfRead>();
        unitOfRead.Setup(x => x.Query<AnyEntity>()).Returns(new InvocationFunc(invocation => Query(invocation.Method.GetGenericArguments()[0])));
        return unitOfRead.Object;
    }

    private IUnitOfWrite UnitOfWrite()
    {
        var unitOfWrite = new Mock<IUnitOfWrite>();
        unitOfWrite.Setup(x => x.Query<AnyEntity>()).Returns(new InvocationFunc(invocation => Query(invocation.Method.GetGenericArguments()[0])));
        unitOfWrite.Setup(x => x.UpsertAsync(It.IsAny<AnyEntity>(), It.IsAny<CancellationToken>()))
            .Returns(new InvocationFunc(invocation =>
            {
                Upserted.Add(invocation.Arguments[0]);
                return Task.CompletedTask;
            }));
        unitOfWrite.Setup(x => x.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> operation, CancellationToken ct) =>
            {
                Transactions++;
                return operation(ct);
            });
        unitOfWrite.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return unitOfWrite.Object;
    }

    [TypeMatcher]
    private sealed class AnyEntity : IEntity, ITypeMatcher
    {
        public bool Matches(Type typeArgument) => true;
    }
}
