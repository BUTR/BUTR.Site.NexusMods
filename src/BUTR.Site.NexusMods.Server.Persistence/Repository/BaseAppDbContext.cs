using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Utils;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Server.Persistence.Extensions;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

using System;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Persistence.Repository;

/// <summary>
/// Use directly for migrations only
/// </summary>
public class BaseAppDbContext : DbContext, IDataProtectionKeyContext
{
    private readonly INpgsqlDataSourceProvider _dataSourceProvider;
    private readonly IEntityConfigurationFactory _entityConfigurationFactory;

    public virtual bool IsReadOnly => false;

    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    public DbSet<AppUserCrashReportFeedbackEntity> UserCrashReportFeedbacks { get; set; } = null!;
    public DbSet<AppUserEntity> Users { get; set; } = null!;
    public DbSet<AppUserLinkedModEntity> UserLinkedMods { get; set; } = null!;
    public DbSet<AppUserLinkedModuleEntity> UserLinkedModules { get; set; } = null!;
    public DbSet<AppUserRoleGrantEntity> UserRoleGrants { get; set; } = null!;
    public DbSet<AppUserToOwnedTenantEntity> UserOwnedTenants { get; set; } = null!;
    public DbSet<UserNotificationPreferenceEntity> UserNotificationPreferences { get; set; } = null!;
    public DbSet<AppUserRevokedTokenEntity> UserRevokedTokens { get; set; } = null!;

    public DbSet<IntegrationEntity> Integrations { get; set; } = null!;
    public DbSet<IntegrationLinkedListingEntity> IntegrationLinkedListings { get; set; } = null!;

    public DbSet<AutocompleteEntity> Autocompletes { get; set; } = null!;

    public DbSet<CrashReportEntity> CrashReports { get; set; } = null!;
    public DbSet<CrashReportToExceptionTypeEntity> CrashReportExceptions { get; set; } = null!;
    public DbSet<CrashReportToFileIdEntity> CrashReportFileIds { get; set; } = null!;
    public DbSet<CrashReportProcessedFileEntity> CrashReportProcessedFiles { get; set; } = null!;
    public DbSet<CrashReportToMetadataEntity> CrashReportMetadatas { get; set; } = null!;
    public DbSet<CrashReportSavedViewEntity> CrashReportSavedViews { get; set; } = null!;

    public DbSet<EventLogEntity> EventLogs { get; set; } = null!;
    public DbSet<WebhookSubscriptionEntity> WebhookSubscriptions { get; set; } = null!;
    public DbSet<WebhookDeliveryEntity> WebhookDeliveries { get; set; } = null!;
    public DbSet<ApiKeyEntity> ApiKeys { get; set; } = null!;

    public DbSet<ExceptionTypeEntity> ExceptionTypes { get; set; } = null!;

    public DbSet<ModEntity> Mods { get; set; } = null!;
    public DbSet<ModListingEntity> ModListings { get; set; } = null!;
    public DbSet<ModLinkedModuleEntity> ModLinkedModules { get; set; } = null!;
    public DbSet<ModToReleaseEntity> ModReleases { get; set; } = null!;

    public DbSet<ModuleEntity> Modules { get; set; } = null!;

    public DbSet<QuartzExecutionLogEntity> QuartzExecutionLogs { get; set; } = null!;
    public DbSet<QuartzExecutionOutputEntity> QuartzExecutionOutputs { get; set; } = null!;

    public DbSet<StatisticsTopExceptionsTypeEntity> StatisticsTopExceptionsTypes { get; set; } = null!;
    public DbSet<StatisticsCrashScoreInvolvedEntity> StatisticsCrashScoreInvolveds { get; set; } = null!;
    public DbSet<StatisticsCrashReportsPerDayEntity> StatisticsCrashReportsPerDays { get; set; } = null!;
    public DbSet<StatisticsCrashReportsPerMonthEntity> StatisticsCrashReportsPerMonths { get; set; } = null!;

    public DbSet<TenantEntity> Tenants { get; set; } = null!;

    public TenantId CurrentTenant { get; set; } = TenantId.Error;

    public BaseAppDbContext(
        INpgsqlDataSourceProvider dataSourceProvider,
        IEntityConfigurationFactory entityConfigurationFactory,
        DbContextOptions<BaseAppDbContext> options) : base(options)
    {
        _dataSourceProvider = dataSourceProvider;
        _entityConfigurationFactory = entityConfigurationFactory;
    }

    protected BaseAppDbContext(
        INpgsqlDataSourceProvider dataSourceProvider,
        IEntityConfigurationFactory entityConfigurationFactory,
        DbContextOptions options) : base(options)
    {
        _dataSourceProvider = dataSourceProvider;
        _entityConfigurationFactory = entityConfigurationFactory;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.RegisterAllInVogenEfCoreConverters();
        configurationBuilder.Properties<ModProviderModId?>().HaveConversion<VogenEfCoreConverters.ModProviderModIdEfCoreValueConverter, VogenEfCoreConverters.ModProviderModIdEfCoreValueComparer>();
        configurationBuilder.Properties<ModId?>().HaveConversion<VogenEfCoreConverters.ModIdEfCoreValueConverter, VogenEfCoreConverters.ModIdEfCoreValueComparer>();
        configurationBuilder.Properties<AppUserId?>().HaveConversion<VogenEfCoreConverters.AppUserIdEfCoreValueConverter, VogenEfCoreConverters.AppUserIdEfCoreValueComparer>();
        configurationBuilder.Properties<NexusModsModId?>().HaveConversion<VogenEfCoreConverters.NexusModsModIdEfCoreValueConverter, VogenEfCoreConverters.NexusModsModIdEfCoreValueComparer>();
        configurationBuilder.Properties<SteamWorkshopModId?>().HaveConversion<VogenEfCoreConverters.SteamWorkshopModIdEfCoreValueConverter, VogenEfCoreConverters.SteamWorkshopModIdEfCoreValueComparer>();
        configurationBuilder.Properties<IntegrationUserId?>().HaveConversion<VogenEfCoreConverters.IntegrationUserIdEfCoreValueConverter, VogenEfCoreConverters.IntegrationUserIdEfCoreValueComparer>();

        configurationBuilder.Properties<CrashReportFileId>().UseCollation("natural");
        configurationBuilder.Properties<CrashReportUrl>().UseCollation("natural");
        configurationBuilder.Properties<GameVersion>().UseCollation("natural");
        configurationBuilder.Properties<GitHubRepositoryId>().UseCollation("natural");
        configurationBuilder.Properties<IntegrationUserId>().UseCollation("natural");
        configurationBuilder.Properties<ModProviderModId>().UseCollation("natural");
        configurationBuilder.Properties<ModProviderUserId>().UseCollation("natural");
        configurationBuilder.Properties<ModName>().UseCollation("natural");
        configurationBuilder.Properties<ModProviderFileId>().UseCollation("natural");
        configurationBuilder.Properties<ModuleId>().UseCollation("natural");
        configurationBuilder.Properties<ModuleVersion>().UseCollation("natural");
        configurationBuilder.Properties<NexusModsUserEMail>().UseCollation("natural");
        configurationBuilder.Properties<NexusModsUserName>().UseCollation("natural");
        configurationBuilder.Properties<SteamUserId>().UseCollation("natural");
        configurationBuilder.Properties<SteamWorkshopModId>().UseCollation("natural");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // The fragment must carry the CLR type and a type mapping: RelationalSqlTranslatingExpressionVisitor
        // silently discards (client-evaluates) any translation whose TypeMapping is null.
        var intTypeMapping = this.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(int))!;
        modelBuilder
            .HasDbFunction(() => PostgresWindowFunctions.CountOverAll())
            .HasTranslation(_ => new SqlFragmentExpression("(count(*) OVER ())::int", typeof(int), intTypeMapping));

        // PostgreSQL's '.' matches newlines, so the greedy '.*' reaches the last "Message: " line. substring is null when
        // nothing matches, whatever its input, so it does not just propagate its arguments' nullability.
        var textTypeMapping = this.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(string))!;
        modelBuilder
            .HasDbFunction(typeof(CrashReportSqlFunctions).GetMethod(nameof(CrashReportSqlFunctions.InnermostExceptionMessage))!)
            .HasTranslation(args => new SqlFunctionExpression(
                "left",
                [
                    new SqlFunctionExpression(
                        "substring",
                        [args[0], new SqlConstantExpression(".*\\nMessage: ([^\\r\\n]*)", typeof(string), textTypeMapping)],
                        nullable: true,
                        argumentsPropagateNullability: [false, false],
                        typeof(string),
                        textTypeMapping),
                    args[1],
                ],
                nullable: true,
                argumentsPropagateNullability: [true, false],
                typeof(string),
                textTypeMapping));

        modelBuilder.HasCollation(
            name: "natural",
            locale: "und-u-kn-true",   // language-neutral + numeric ordering; NaturalStringComparer mirrors it in C#
            provider: "icu",
            deterministic: true       // nondeterministic collations cannot back LIKE / pattern matching
        );

        _entityConfigurationFactory.DbContext = this;
        modelBuilder.ApplyEntityConfigurations(_entityConfigurationFactory);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            foreach (var property in entityType.GetProperties())
            {
                if (property.GetMaxLength() is null && VogenUtils.TryGetMaxLength(property.ClrType, out var maxLength))
                    property.SetMaxLength(maxLength);
            }
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        var dataSource = IsReadOnly ? _dataSourceProvider.ReadDataSource() : _dataSourceProvider.WriteDataSource();

        optionsBuilder
            .ConfigureWarnings(x => x.Ignore(CoreEventId.SensitiveDataLoggingEnabledWarning))
            .ConfigureWarnings(x => x.Ignore(RelationalEventId.ModelValidationKeyDefaultValueWarning))
            .UseNpgsql(dataSource, opt =>
            {
                opt.MigrationsHistoryTable("ef_migrations_history", "ef");

                opt.UseNodaTime();

                opt.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            })
            .UseAllCheckConstraints()
#if DEBUG
            .EnableSensitiveDataLogging()
#endif
            ;
    }

    private bool _isDisposed;
    public sealed override void Dispose()
    {
        if (!_isDisposed)
        {
            foreach (var disposable in ChangeTracker.Entries<IDisposable>())
            {
                disposable.Entity.Dispose();
            }
            _isDisposed = true;
        }

        base.Dispose();
        GC.SuppressFinalize(this);
    }

    public sealed override async ValueTask DisposeAsync()
    {
        if (!_isDisposed)
        {
            foreach (var disposable in ChangeTracker.Entries<IDisposable>())
            {
                disposable.Entity.Dispose();
            }
            foreach (var disposable in ChangeTracker.Entries<IAsyncDisposable>())
            {
                await disposable.Entity.DisposeAsync();
            }
            _isDisposed = true;
        }

        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}