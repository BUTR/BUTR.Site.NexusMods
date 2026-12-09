using BUTR.Site.NexusMods.Application;
using BUTR.Site.NexusMods.Application.CrashReport.Options;
using BUTR.Site.NexusMods.Application.Discord.Options;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.Application.GitHub.Options;
using BUTR.Site.NexusMods.Application.ModuleManifests.Options;
using BUTR.Site.NexusMods.Application.NexusMods.Options;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.Application.Shared.Options;
using BUTR.Site.NexusMods.Application.Steam.Options;
using BUTR.Site.NexusMods.Application.Validation;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Server;
using BUTR.Site.NexusMods.Server.ApiResults.Extensions;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.RateLimiting;
using BUTR.Site.NexusMods.Server.Csv.Extensions;
using BUTR.Site.NexusMods.Server.Extensions;
using BUTR.Site.NexusMods.Server.Jobs;
using BUTR.Site.NexusMods.Server.Mcp;
using BUTR.Site.NexusMods.Server.OpenApi;
using BUTR.Site.NexusMods.Server.Options;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Services;
using BUTR.Site.NexusMods.Server.StreamingMultipartResults.Extensions;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;
using BUTR.Site.NexusMods.Server.Utils.BindingSources;
using BUTR.Site.NexusMods.Server.Utils.Kebab;
using BUTR.Site.NexusMods.Server.Utils.Logging;
using BUTR.Site.NexusMods.Server.Utils.RequestValidation;
using BUTR.Site.NexusMods.Server.Utils.Routing;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Extensions;
using NodaTime.Serialization.SystemTextJson;

using Quartz;

using Scalar.AspNetCore;

using Serilog;
using Serilog.Events;

using System;
using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

const string ConnectionStringsSectionName = "ConnectionStrings";
const string CrashReporterSectionName = "CrashReporter";
const string NexusModsSectionName = "NexusMods";
const string NexusModsUsersSectionName = "NexusModsUsers";
const string GitHubSectionName = "GitHub";
const string DiscordSectionName = "Discord";
const string SteamAPISectionName = "SteamAPI";
const string SteamDepotSectionName = "SteamDepot";
const string ParsingSectionName = "Parsing";
const string EmailSectionName = "Email";
const string EventingSectionName = "Eventing";
const string OltpSectionName = "Oltp";
const string CorsSectionName = "Cors";
const string ForwardedHeadersSectionName = "ForwardedHeaders";
const string DefaultAuthenticationScheme = "AppOrApiKey";

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting web application");

    var builder = WebApplication.CreateSlimBuilder(args);

    var oltpSection = builder.Configuration.GetSection(OltpSectionName);
    var otlpOptions = oltpSection.Get<OtlpOptions>() ?? new OtlpOptions();

    // Serilog forwards to every registered logger provider when OTLP log export is on; only the OTLP one may receive.
    builder.Logging.ClearProviders();
    builder.Services.AddSerilog((sp, configuration) =>
    {
        configuration
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(sp);
    }, writeToProviders: OtlpOptions.TryGetEndpoint(otlpOptions.LoggingEndpoint, out _));
    builder.Services.AddOtlpExport(otlpOptions, builder.Environment);

    var connectionStringSection = builder.Configuration.GetSection(ConnectionStringsSectionName);
    var crashReporterSection = builder.Configuration.GetSection(CrashReporterSectionName);
    var nexusModsSection = builder.Configuration.GetSection(NexusModsSectionName);
    var nexusModsUsersSection = builder.Configuration.GetSection(NexusModsUsersSectionName);
    var gitHubSection = builder.Configuration.GetSection(GitHubSectionName);
    var discordSection = builder.Configuration.GetSection(DiscordSectionName);
    var steamAPISection = builder.Configuration.GetSection(SteamAPISectionName);
    var steamDepotSection = builder.Configuration.GetSection(SteamDepotSectionName);
    var parsingSection = builder.Configuration.GetSection(ParsingSectionName);
    var emailSection = builder.Configuration.GetSection(EmailSectionName);
    var eventingSection = builder.Configuration.GetSection(EventingSectionName);
    var corsSection = builder.Configuration.GetSection(CorsSectionName);
    var forwardedHeadersSection = builder.Configuration.GetSection(ForwardedHeadersSectionName);

    builder.Services.ConfigureHttpJsonOptions(options =>
    {
        options.SerializerOptions.TypeInfoResolverChain.Insert(0, WebJsonSerializerContext.Default);
        options.SerializerOptions.TypeInfoResolverChain.Insert(1, SerializerContext.Default);
        // Must match the MVC options (Configure): enums as PascalCase name strings. EnumSchemaTransformer inspects this
        // converter to decide the enum schema shape.
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.SerializerOptions.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
    });

    builder.Services.AddOptions<JsonSerializerOptions>().Configure(opt => Configure(opt));
    builder.Services.AddValidatedOptions<ConnectionStringsOptions, ConnectionStringsOptionsValidator>(connectionStringSection);
    builder.Services.AddValidatedOptions<CrashReporterOptions, CrashReporterOptionsValidator>(crashReporterSection);
    builder.Services.AddValidatedOptions<NexusModsOptions, NexusModsOptionsValidator>(nexusModsSection);
    builder.Services.AddValidatedOptions<NexusModsUsersOptions, NexusModsUsersOptionsValidator>(nexusModsUsersSection);
    builder.Services.AddValidatedOptions<GitHubOptions, GitHubOptionsValidator>(gitHubSection);
    builder.Services.AddValidatedOptions<DiscordOptions, DiscordOptionsValidator>(discordSection);
    builder.Services.AddValidatedOptions<SteamAPIOptions, SteamAPIOptionsValidator>(steamAPISection);
    builder.Services.AddValidatedOptions<SteamDepotOptions, SteamDepotOptionsValidator>(steamDepotSection);
    builder.Services.AddValidatedOptions<ParsingOptions, ParsingOptionsValidator>(parsingSection);
    builder.Services.AddValidatedOptions<EmailOptions, EmailOptionsValidator>(emailSection);
    builder.Services.AddValidatedOptions<EventingOptions, EventingOptionsValidator>(eventingSection);
    builder.Services.AddValidatedOptions<OtlpOptions, OtlpOptionsValidator>(oltpSection);
    builder.Services.AddValidatedOptions<CrossOriginOptions, CrossOriginOptionsValidator>(corsSection);
    builder.Services.AddValidatedOptions<TrustedProxiesOptions, TrustedProxiesOptionsValidator>(forwardedHeadersSection);

    builder.Services.AddPersistence();
    builder.Services.AddApplication();
    builder.Services.ConfigureServices_BUTR_Site_NexusMods_Server();

    builder.Services.AddDataProtection()
        .SetApplicationName("BUTR.Site.NexusMods")
        .PersistKeysToDbContext<BaseAppDbContext>();

    builder.Services.AddHealthChecks()
        .AddCheck<DatabaseHealthCheck>("database", tags: [DatabaseHealthCheck.ReadyTag]);

    builder.Services.AddMemoryCache();
    builder.Services.AddDistributedMemoryCache();

    builder.Services.AddHttpContextAccessor();

    builder.Services.AddSingleton<IClock>(sp => sp.GetRequiredService<TimeProvider>().ToClock());
    builder.Services.AddSingleton<UntrustedProxyDetector>();

    builder.Services.AddStreamingMultipartResult();
    builder.Services.AddHttpContextAccessor();

    builder.Services
        .AddScoped<TenantMiddleware>()
        .AddScoped<TenantAccessMiddleware>()
        .AddScoped<AmbiguousCredentialsMiddleware>()
        .AddTransient<IClaimsTransformation, TenantClaimsFromJwt>()
        // The default scheme picks the handler per request, so UseAuthentication already resolves API-key callers and
        // TenantAccessMiddleware sees their roles; with the bearer scheme as default they reached it anonymous.
        .AddAuthentication(DefaultAuthenticationScheme)
        .AddPolicyScheme(DefaultAuthenticationScheme, null, o => o.ForwardDefaultSelector = ctx => ApiKeyAuthHandler.IsPresent(ctx.Request)
            ? ApiKeyAuthenticationDefaults.AuthenticationScheme
            : AppAuthenticationDefaults.AuthenticationScheme)
        .AddScheme<AuthenticationSchemeOptions, AppAuthHandler>(AppAuthenticationDefaults.AuthenticationScheme, null)
        .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthHandler>(ApiKeyAuthenticationDefaults.AuthenticationScheme, null);
    builder.Services.AddRateLimiter(RateLimitPolicies.Configure);

    builder.Services.AddAuthorizationBuilder()
        .AddPolicy(AppBearerOnlyAuthorizationAttribute.PolicyName, AppBearerOnlyAuthorizationAttribute.Configure);

    builder.Services.Configure<RouteOptions>(o =>
    {
        o.ConstraintMap["kebab"] = typeof(ToKebabParameterTransformer);
        o.ConstraintMap["modId"] = typeof(ModIdRouteConstraint);
        o.ConstraintMap["crashReportViewId"] = typeof(CrashReportSavedViewIdRouteConstraint);
        o.ConstraintMap["apiKeyId"] = typeof(ApiKeyIdRouteConstraint);
        o.ConstraintMap["webhookSubscriptionId"] = typeof(WebhookSubscriptionIdRouteConstraint);
    });
    builder.Services.AddControllersWithAPIResult(o =>
    {
        o.ValueProviderFactories.Insert(0, new KebabQueryValueProviderFactory());
        o.AddCsvOutputFormatters();

        o.ValueProviderFactories.Add(new ClaimsValueProviderFactory());
        o.ModelValidatorProviders.Add(new UninitializedValueObjectValidatorProvider());

        o.Conventions.Add(new RouteTokenTransformerConvention(new ToKebabParameterTransformer()));
    }).AddJsonOptions(opt => Configure(opt.JsonSerializerOptions));
    // PostConfigure: the JSON input formatter is added by the MVC setup, which must have run first.
    builder.Services.PostConfigure<MvcOptions>(NulRejectingInputFormatter.Install);
    builder.Services.TryAddEnumerable(ServiceDescriptor.Transient<IApiDescriptionProvider, KebabCaseApiDescriptionProvider>());

    builder.Services.AddResponseCompression(opt =>
    {
        opt.Providers.Add<BrotliCompressionProvider>();
        opt.Providers.Add<GzipCompressionProvider>();
    });
    builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    {
        options.Level = CompressionLevel.Fastest;
    });
    builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    {
        options.Level = CompressionLevel.SmallestSize;
    });

    builder.Services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<TrustedProxiesOptions>>((options, trustedProxies) =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        trustedProxies.Value.ApplyTo(options);
    });

    builder.Services.AddResponseCaching();

    builder.Services.AddCors();
    builder.Services.AddOptions<CorsOptions>().Configure<IOptions<CrossOriginOptions>>((options, crossOrigin) =>
    {
        options.AddPolicy(CrossOriginOptions.PolicyName, crossOrigin.Value.BuildPolicy());
    });

    builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpMessageHandlerBuilderFilter, SyncLoggingHttpMessageHandlerBuilderFilter>());

    builder.Services.AddOpenApi(o =>
    {
        o.ConfigureNodaTime();

        o.AddOperationTransformer<AddOperationIdsAndDescriptions>();

        o.AddDocumentTransformer<AddTenantSecurityScheme>();
        o.AddOperationTransformer<ApplyTenantSecurityRequirement>();

        o.AddDocumentTransformer<AddAuthenticationSecurityScheme>();
        o.AddOperationTransformer<ApplyAuthenticationSecurityRequirement>();

        o.AddDocumentTransformer<AddApiKeySecurityScheme>();
        o.AddOperationTransformer<ApplyApiKeySecurityRequirement>();

        o.AddOperationTransformer<AddRequiredSupport>();
        o.AddSchemaTransformer<UIntParamSchemaTransformer>();
        o.AddSchemaTransformer<EnumSchemaTransformer>();
        o.AddSchemaTransformer<VogenSchemaTransformer>();
        o.AddOperationTransformer<VogenSchemaTransformer2>();
        o.AddOperationTransformer<RemoveInlineTenantHeaderParameter>();

        o.AddOperationTransformer<PruneTextMediaTypesOperationTransformer>();
        o.AddOperationTransformer<ApplyProducesFromReturnTypeTransformer>();
        o.AddOperationTransformer<AuthResponsesOperationTransformer>();
    });

    builder.Services.AddMcpServer()
        .WithHttpTransport(o => o.Stateless = true)
        .WithTools<CrashTriageTools>();

    builder.Services.AddQuartz(opt =>
    {
        opt.UseJobFactory<LogCapturingJobFactory>();

        opt.AddJobListener<IQuartzEventProviderService>(sp => sp.GetRequiredService<IQuartzEventProviderService>());
        opt.AddTriggerListener<IQuartzEventProviderService>(sp => sp.GetRequiredService<IQuartzEventProviderService>());

        string AtEveryFirstDayOfMonth(int hour = 0) => $"0 0 {hour} 1 * ? *";
        string AtEveryLastDayOfMonth(int hour = 0) => $"0 0 {hour} L * ? *";
        string AtEveryMonday(int hour = 0) => $"0 0 {hour} ? * MON *";
        string AtEveryDay(int hour = 0) => $"0 0 {hour} ? * *";
        string AtEveryHour() => "0 0 * * * ?";
        string AtEveryMinute() => "0 * * * * ?";

        // Delivery outboxes: a new row triggers its job right after commit (QuartzDeliveryTrigger); the minute schedule
        // retries failures and catches rows whose trigger was lost. Idle runs are a cheap no-op query.
        opt.AddJob<WebhookDeliveryJob>(CronScheduleBuilder.CronSchedule(AtEveryMinute()).InTimeZone(TimeZoneInfo.Utc));
        // Users are global, so one notification or confirmation run covers every tenant.
        opt.AddGlobalJob<NotificationDeliveryJob>(CronScheduleBuilder.CronSchedule(AtEveryMinute()).InTimeZone(TimeZoneInfo.Utc));
        opt.AddGlobalJob<EmailConfirmationDeliveryJob>(CronScheduleBuilder.CronSchedule(AtEveryMinute()).InTimeZone(TimeZoneInfo.Utc));

        // Hourly
        opt.AddJob<CrashReportProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryHour()).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<AutocompleteProcessorProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryHour()).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<TopExceptionsTypesAnalyzerProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryHour()).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<CrashReportAnalyzerProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryHour()).InTimeZone(TimeZoneInfo.Utc));

        // Daily
        opt.AddJob<CrashReportsPerDayAnalyzerJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(00)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<CrashReportSearchReconciliationJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(00)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<QuartzLogHistoryManagerExecutionLogsJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(00)).InTimeZone(TimeZoneInfo.Utc));
        // Global jobs log under TenantId.None, which the per-tenant instances do not clean.
        opt.AddGlobalJob<QuartzLogHistoryManagerExecutionLogsJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(00)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<NexusModsModFileUpdatesProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(00)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<SteamWorkshopItemUpdatesProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(00)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddGlobalJob<IntegrationHealthJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(03)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddGlobalJob<GitHubMergedPullRequestReconciliationJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(02)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<EventingCleanupJob>(CronScheduleBuilder.CronSchedule(AtEveryDay(01)).InTimeZone(TimeZoneInfo.Utc));

        // Monthly
        opt.AddJob<CrashReportsPerMonthAnalyzerJob>(CronScheduleBuilder.CronSchedule(AtEveryFirstDayOfMonth(00)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<SteamWorkshopItemProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryFirstDayOfMonth(06)).InTimeZone(TimeZoneInfo.Utc));
        opt.AddJob<NexusModsModFileProcessorJob>(CronScheduleBuilder.CronSchedule(AtEveryFirstDayOfMonth(06)).InTimeZone(TimeZoneInfo.Utc));

        // Manual
        opt.AddJob<CrashReportAllProcessorJob>();
        opt.AddJob<NexusModsModFileSampleProcessorJob>();
        opt.AddJob<SteamWorkshopItemSampleProcessorJob>();
        opt.AddJob<SteamWorkshopItemReprocessorJob>();
        opt.AddJob<CrashReportLegacyExceptionCleanupJob>();

        // At startup: recovers GitHub webhook inbox rows whose inline processing failed or was interrupted.
        opt.AddGlobalJobAtStartup<GitHubWebhookEventSweepJob>();
    });
    builder.Services.AddQuartzHostedService(options =>
    {
        options.AwaitApplicationStarted = false;
        options.WaitForJobsToComplete = true;
    });

    var app = builder.Build();

    app.UseForwardedHeaders();
    app.Use(app.Services.GetRequiredService<UntrustedProxyDetector>().InvokeAsync);

    app.UseResponseCompression();

    if (app.Environment.IsDevelopment())
    {
        app.UseDeveloperExceptionPage();
    }
    else
    {
        app.UseExceptionHandler();
    }

    app.Use(ClientAbortedRequests.InvokeAsync);
    app.Use(KnownExceptionsMiddleware.InvokeAsync);

    app.MapOpenApi()
        .AllowAnonymous()
        .DisableHttpMetrics();
    app.MapScalarApiReference();

    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = static _ => false })
        .AllowAnonymous()
        .DisableHttpMetrics();
    app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = static check => check.Tags.Contains(DatabaseHealthCheck.ReadyTag) })
        .AllowAnonymous()
        .DisableHttpMetrics();

    app.UseRouting();
    if (app.Services.GetRequiredService<IOptions<CrossOriginOptions>>().Value.IsEnabled(app.Environment.IsDevelopment()))
        app.UseCors(CrossOriginOptions.PolicyName);
    app.UseResponseCaching();
    app.UseMiddleware<AmbiguousCredentialsMiddleware>();
    app.UseMiddleware<TenantMiddleware>();
    app.UseAuthentication();
    app.UseRateLimiter();
    app.UseMiddleware<TenantAccessMiddleware>();
    app.UseAuthorization();
    app.MapControllerRoute(
        name: "default",
        pattern: "{controller:kebab}/{action:kebab}/{id?}");

    app.MapMcp("/mcp")
        .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = ApiKeyAuthenticationDefaults.AuthenticationScheme })
        .WithMetadata(new TenantRequiredAttribute());

    // The host validates options only inside RunAsync; check them before the migration touches the database.
    app.Services.GetService<IStartupValidator>()?.Validate();

    if (!app.Environment.IsDevelopment() && !app.Services.GetRequiredService<IOptions<ParsingOptions>>().Value.UsesService)
        Log.Warning("No parsing service is configured ({Section}:Endpoint); untrusted mod files are downloaded and parsed inside this process", ParsingSectionName);

    await app.SeedDbContextAsync<BaseAppDbContext>();

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    // A non-zero exit code lets restart policies keyed on exit codes treat a fatal startup failure as a crash.
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

return;

static JsonSerializerOptions Configure(JsonSerializerOptions opt)
{
    opt.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    opt.PropertyNameCaseInsensitive = true;
    opt.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
    // Enums serialize as their PascalCase names with no naming policy (e.g. "NexusMods", "Steam"); the OpenAPI schema
    // and the generated clients rely on the verbatim member name.
    opt.Converters.Add(new JsonStringEnumConverter());
    opt.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
    return opt;
}