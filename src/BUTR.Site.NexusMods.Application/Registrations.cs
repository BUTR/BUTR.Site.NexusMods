using BUTR.Site.NexusMods.Application.Behaviors;
using BUTR.Site.NexusMods.Application.CrashReport.HttpClients;
using BUTR.Site.NexusMods.Application.CrashReport.Options;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Services;
using BUTR.Site.NexusMods.Application.Eventing;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.Application.Eventing.Services;
using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.GitHub.Services;
using BUTR.Site.NexusMods.Application.GOG.HttpClients;
using BUTR.Site.NexusMods.Application.GOG.Services;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.ModuleManifests.Options;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Services;
using BUTR.Site.NexusMods.Application.NexusModsMod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;

using Mediator;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Polly;
using Polly.Contrib.WaitAndRetry;
using Polly.Extensions.Http;
using Polly.Retry;

using System;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

namespace BUTR.Site.NexusMods.Application;

public static class RegistrationExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddKeyedScoped<IIntegrationService, IntegrationService>(IntegrationType.NexusMods);
        services.AddKeyedScoped<IIntegrationService, IntegrationService>(IntegrationType.Discord);
        services.AddKeyedScoped<IIntegrationService, IntegrationService>(IntegrationType.GOG);
        services.AddKeyedScoped<IIntegrationService, IntegrationService>(IntegrationType.Steam);
        services.AddKeyedScoped<IIntegrationService, IntegrationService>(IntegrationType.GitHub);

        // Steam has no stored credential (OpenID), so it gets no health validator and the sweep skips it.
        services.AddKeyedScoped<IIntegrationHealthValidator, NexusModsIntegrationHealthValidator>(IntegrationType.NexusMods);
        services.AddKeyedScoped<IIntegrationHealthValidator, DiscordIntegrationHealthValidator>(IntegrationType.Discord);
        services.AddKeyedScoped<IIntegrationHealthValidator, GOGIntegrationHealthValidator>(IntegrationType.GOG);
        services.AddKeyedScoped<IIntegrationHealthValidator, GitHubIntegrationHealthValidator>(IntegrationType.GitHub);

        services.AddKeyedScoped<IModListingVerifier, NexusModsModListingVerifier>(ModProviderType.NexusModsMod);
        services.AddKeyedScoped<IModListingVerifier, SteamModListingVerifier>(ModProviderType.SteamWorkshopItem);
        services.AddKeyedScoped<IModListingVerifier, GitHubModListingVerifier>(ModProviderType.GitHubRepository);

        var assemblyName = Assembly.GetExecutingAssembly().GetName();
        var userAgent = $"{assemblyName.Name ?? "ERROR"} v{assemblyName.Version?.ToString() ?? "ERROR"} (github.com/BUTR)";

        services.AddMediator(x =>
        {
            x.ServiceLifetime = ServiceLifetime.Scoped;
            x.GenerateTypesAsInternal = true;
            x.Namespace = "BUTR.Site.NexusMods.Application";
        });
        services.AddSingleton(typeof(IPipelineBehavior<,>), typeof(ExceptionToResultBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        services.ConfigureServices_BUTR_Site_NexusMods_Application();

        services.AddKeyedScoped<ICrashReportDiagnosticService, BannerlordCrashReportDiagnosticService>(TenantId.Bannerlord);
        services.AddKeyedSingleton<ICrashReportModuleCatalog, BannerlordCrashReportModuleCatalog>(TenantId.Bannerlord);

        services.AddHttpClient(string.Empty).ConfigureHttpClient((_, client) =>
        {
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        // Untrusted mod files and crash reports are downloaded and parsed by the parsing service when one is
        // configured, in this process otherwise.
        services.AddHttpClient<ParsingHttpClient>().ConfigureHttpClient((sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<ParsingOptions>>().Value;
            if (opts.UsesService)
                client.BaseAddress = new Uri(opts.Endpoint.EndsWith('/') ? opts.Endpoint : $"{opts.Endpoint}/");
            client.Timeout = opts.Timeout ?? ParsingHttpClient.DefaultTimeout;
            client.MaxResponseContentBufferSize = ParsingHttpClient.MaxResponseSize;
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        })
            // A host that does not answer at all must read as unavailable within seconds, not after the OS gives up.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) })
            .AddTypedClient((client, sp) =>
            {
                var opts = sp.GetRequiredService<IOptions<ParsingOptions>>().Value;
                return new ParsingHttpClient(client, sp.GetRequiredService<ParsingGate>(), opts.CrashReportTimeout, opts.DiagnosticsTimeout);
            });
        services.AddSingleton(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<ParsingOptions>>().Value;
            return new ParsingGate(opts.MaxConcurrentRequests, opts.MaxConcurrentCrashReportRequests, opts.MaxConcurrentDiagnosticsRequests);
        });
        services.AddTransient<IParsingClient>(sp => sp.GetRequiredService<IOptions<ParsingOptions>>().Value.UsesService
            ? sp.GetRequiredService<ParsingHttpClient>()
            : new InProcessParsingClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient(string.Empty), sp.GetRequiredService<TimeProvider>()));

        services.AddHttpClient<INexusModsApiClient, NexusModsApiClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://api.nexusmods.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        });
        services.AddHttpClient<INexusModsApiV2Client, NexusModsApiV2Client>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://api.nexusmods.com/v2/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<INexusModsApiV3Client, NexusModsApiV3Client>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://api.nexusmods.com/v3/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<INexusModsUserClient, NexusModsUserClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://users.nexusmods.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<ICrashReporterClient, CrashReporterClient>().ConfigureHttpClient((sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<CrashReporterOptions>>().Value;
            client.BaseAddress = new Uri(opts.Endpoint);
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.ASCII.GetBytes($"{opts.Username}:{opts.Password}")));
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<IGitHubClient, GitHubClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://github.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<IGitHubAPIClient, GitHubAPIClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://api.github.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<IDiscordClient, DiscordClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://discord.com/api/");
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<ISteamCommunityClient, SteamCommunityClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://steamcommunity.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<ISteamAPIClient, SteamAPIClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://api.steampowered.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<IGOGAuthClient, GOGAuthClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://auth.gog.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());
        services.AddHttpClient<IGOGEmbedClient, GOGEmbedClient>().ConfigureHttpClient((_, client) =>
        {
            client.BaseAddress = new Uri("https://embed.gog.com/");
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).AddPolicyHandler(GetRetryPolicy());

        services.AddHttpClient<IWebhookDeliveryClient, WebhookDeliveryClient>().ConfigureHttpClient((_, client) =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        }).ConfigurePrimaryHttpMessageHandler(sp =>
        {
            // Insecure mode (development and tests) has no address guard, so it keeps the default proxy.
            if (sp.GetRequiredService<IOptions<EventingOptions>>().Value.AllowInsecureWebhookUrls)
                return new SocketsHttpHandler { AllowAutoRedirect = false };

            return new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                // A proxy would be the connection's target, so the guard below would vet it instead of the webhook host.
                UseProxy = false,
                ConnectCallback = async (context, ct) =>
                {
                    var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
                    var allowed = addresses.Where(a => !PrivateNetworkGuard.IsBlocked(a)).ToArray();
                    if (allowed.Length == 0)
                        throw new IOException("Webhook target resolves to a disallowed address.");

                    var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    try
                    {
                        await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, ct);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }
                },
            };
        });

        return services;
    }

    private static AsyncRetryPolicy<HttpResponseMessage> GetRetryPolicy()
    {
        var delay = Backoff.DecorrelatedJitterBackoffV2(medianFirstRetryDelay: TimeSpan.FromSeconds(1), retryCount: 5);
        return Policy<HttpResponseMessage>
            .Handle<HttpRequestException>()
            .OrTransientHttpStatusCode()
            .WaitAndRetryAsync(delay);
    }
}