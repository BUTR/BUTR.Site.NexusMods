using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Tests.Persistence;

/// <summary>
/// Builds the EF Core model once, offline (model building opens no connection). Entity collection navigations are
/// exposed as <see cref="IReadOnlyCollection{T}"/> over a private <c>_camelCase</c> backing field that EF must
/// discover by convention; if it cannot, EF throws while finalizing the model and this fixture fails to construct.
/// </summary>
public sealed class ModelBuildFixture : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly BaseAppDbContext _context;

    public IModel Model { get; }

    public ModelBuildFixture()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        // Configs take ITenantContextAccessor in their constructor but never call it during model build.
        services.AddSingleton(Mock.Of<ITenantContextAccessor>());
        // The model builds offline, so a data source over a dummy connection string is enough; nothing connects.
        services.AddSingleton<INpgsqlDataSourceProvider, FakeNpgsqlDataSourceProvider>();
        services.AddPersistence();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();

        var factory = _scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContextWrite>>();
        _context = factory.CreateDbContext();
        Model = _context.Model; // forces OnModelCreating
    }

    public void Dispose()
    {
        _context.Dispose();
        _scope.Dispose();
        _provider.Dispose();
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

public sealed class ModelBuildTests : IClassFixture<ModelBuildFixture>
{
    private readonly ModelBuildFixture _fixture;

    public ModelBuildTests(ModelBuildFixture fixture) => _fixture = fixture;

    [Fact]
    public void Model_Builds()
    {
        // Fixture construction already forced the model build; reaching here means it succeeded.
        Assert.NotNull(_fixture.Model);
        Assert.NotEmpty(_fixture.Model.GetEntityTypes());
    }

    [Fact]
    public void CollectionNavigations_AreBackedByConventionNamedFields()
    {
        var collectionNavs = _fixture.Model.GetEntityTypes()
            .SelectMany(e => e.GetNavigations())
            .Where(n => n.IsCollection)
            .ToArray();

        Assert.NotEmpty(collectionNavs);

        foreach (var nav in collectionNavs)
        {
            // Every read-only collection navigation must resolve to a backing field named by the EF convention:
            // '_' + camelCased property name.
            Assert.NotNull(nav.FieldInfo);
            var expected = "_" + char.ToLowerInvariant(nav.Name[0]) + nav.Name[1..];
            Assert.Equal(expected, nav.FieldInfo!.Name);
        }
    }

    [Theory]
    [InlineData(typeof(CrashReportEntity), nameof(CrashReportEntity.Modules), "_modules")]
    [InlineData(typeof(CrashReportEntity), nameof(CrashReportEntity.Exceptions), "_exceptions")]
    [InlineData(typeof(CrashReportEntity), nameof(CrashReportEntity.Files), "_files")]
    [InlineData(typeof(CrashReportEntity), nameof(CrashReportEntity.UserFeedbacks), "_userFeedbacks")]
    [InlineData(typeof(CrashReportSearchEntity), nameof(CrashReportSearchEntity.InvolvedModules), "_involvedModules")]
    [InlineData(typeof(ModEntity), nameof(ModEntity.Listings), "_listings")]
    [InlineData(typeof(ModEntity), nameof(ModEntity.LinkedUsers), "_linkedUsers")]
    [InlineData(typeof(ModuleEntity), nameof(ModuleEntity.LinkedMods), "_linkedMods")]
    public void ConvertedNavigation_IsMappedToItsBackingField(Type entityType, string navigationName, string expectedField)
    {
        var entity = _fixture.Model.FindEntityType(entityType);
        Assert.NotNull(entity);

        var navigation = entity!.FindNavigation(navigationName);
        Assert.NotNull(navigation);
        Assert.True(navigation!.IsCollection);
        Assert.Equal(expectedField, navigation.FieldInfo?.Name);
    }
}