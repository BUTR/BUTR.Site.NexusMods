using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using NodaTime;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Tests.Persistence;

/// <summary>
/// After an upsert the written graph is tracked as unchanged; entities tracked before the upsert keep their pending changes.
/// Change tracking only, no database required.
/// </summary>
public sealed class UpsertTrackingTests : IDisposable
{
    private static readonly AppUserId UserId = AppUserId.From(Guid.Parse("0190a1b2-0000-7000-8000-000000000001"));

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AppDbContextWrite _context;

    public UpsertTrackingTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<ITenantContextAccessor>());
        services.AddSingleton(Mock.Of<BUTR.Site.NexusMods.Domain.Dispatch.IEventPublisher>());
        services.AddSingleton<INpgsqlDataSourceProvider, FakeNpgsqlDataSourceProvider>();
        services.AddPersistence();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _context = _scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContextWrite>>().CreateDbContext();
        _context.CurrentTenant = TenantId.None;
    }

    public void Dispose()
    {
        _context.Dispose();
        _scope.Dispose();
        _provider.Dispose();
    }

    private AppUserEntity TrackModifiedUser()
    {
        var user = AppUserEntity.Create(UserId);
        _context.Attach(user);
        user.SetDiscordNotificationDelivery(DiscordNotificationMode.Webhook, "https://discord.com/api/webhooks/1/token");
        _context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Modified, _context.Entry(user).State);
        return user;
    }

    private static CrashReportFingerprintEntity Fingerprint(string fingerprint, AppUserEntity? user) => new()
    {
        TenantId = TenantId.Bannerlord,
        Fingerprint = fingerprint,
        UserId = UserId,
        Status = CrashReportFingerprintStatus.Fixed,
        Comment = "Fixed",
        UpdatedAt = Instant.FromUnixTimeSeconds(1_700_000_000),
        User = user!,
    };

    [Fact]
    public void TrackAsUnchanged_KeepsAlreadyTrackedModifiedPrincipalModified()
    {
        var user = TrackModifiedUser();
        var preference = UserNotificationPreferenceEntity.Create(UserId, NotificationType.NewCrashReport, NotificationChannel.Email);

        UpsertTracking.TrackAsUnchanged(_context, preference);

        Assert.Equal(EntityState.Unchanged, _context.Entry(preference).State);
        Assert.Equal(EntityState.Modified, _context.Entry(user).State);
        Assert.True(_context.Entry(user).Property(x => x.DiscordWebhookUrl).IsModified);
    }

    [Fact]
    public void TrackAsUnchanged_RowsCarryingDistinctInstancesOfOneUser_DoNotConflict()
    {
        var first = Fingerprint("8M4SFHDNM7GXR", AppUserEntity.Create(UserId));
        var second = Fingerprint("ABCDEFGH1234K", AppUserEntity.Create(UserId));

        UpsertTracking.TrackAsUnchanged(_context, first);
        UpsertTracking.TrackAsUnchanged(_context, second);

        Assert.Equal(EntityState.Unchanged, _context.Entry(first).State);
        Assert.Equal(EntityState.Unchanged, _context.Entry(second).State);
        Assert.Single(_context.ChangeTracker.Entries<AppUserEntity>());
    }

    [Fact]
    public void TrackAsUnchanged_FingerprintsFromCreate_KeepTrackedUserModified()
    {
        var user = TrackModifiedUser();
        var first = CrashReportFingerprintEntity.Create(TenantId.Bannerlord, "8M4SFHDNM7GXR", CrashReportFingerprintStatus.Fixed, "Fixed", UserId, Instant.FromUnixTimeSeconds(1_700_000_000));
        var second = CrashReportFingerprintEntity.Create(TenantId.Bannerlord, "ABCDEFGH1234K", CrashReportFingerprintStatus.Fixed, "Fixed", UserId, Instant.FromUnixTimeSeconds(1_700_000_000));

        UpsertTracking.TrackAsUnchanged(_context, first);
        UpsertTracking.TrackAsUnchanged(_context, second);

        Assert.Equal(EntityState.Modified, _context.Entry(user).State);
        Assert.Single(_context.ChangeTracker.Entries<AppUserEntity>());
    }

    [Fact]
    public void TrackAsUnchanged_SameRowTwice_TracksOneInstance()
    {
        var first = Fingerprint("8M4SFHDNM7GXR", null);
        var second = Fingerprint("8M4SFHDNM7GXR", null);

        UpsertTracking.TrackAsUnchanged(_context, first);
        UpsertTracking.DetachSuperseded(_context, _context.Entry(second));
        UpsertTracking.TrackAsUnchanged(_context, second);

        Assert.Equal(EntityState.Detached, _context.Entry(first).State);
        Assert.Equal(EntityState.Unchanged, _context.Entry(second).State);
    }

    [Fact]
    public void DetachSuperseded_LeavesRelatedTrackedEntitiesAlone()
    {
        var user = TrackModifiedUser();
        var stale = Fingerprint("8M4SFHDNM7GXR", user);
        _context.Entry(stale).State = EntityState.Unchanged;
        var fresh = Fingerprint("8M4SFHDNM7GXR", null);

        UpsertTracking.DetachSuperseded(_context, _context.Entry(fresh));

        Assert.Equal(EntityState.Detached, _context.Entry(stale).State);
        Assert.Equal(EntityState.Modified, _context.Entry(user).State);
    }

    [Fact]
    public void DetachIfAdded_LeavesNonAddedEntitiesTracked()
    {
        var user = TrackModifiedUser();
        var added = Fingerprint("8M4SFHDNM7GXR", user);
        _context.Add(added);

        UpsertTracking.DetachIfAdded(_context, added);
        UpsertTracking.DetachIfAdded(_context, user);

        Assert.Equal(EntityState.Detached, _context.Entry(added).State);
        Assert.Equal(EntityState.Modified, _context.Entry(user).State);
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
