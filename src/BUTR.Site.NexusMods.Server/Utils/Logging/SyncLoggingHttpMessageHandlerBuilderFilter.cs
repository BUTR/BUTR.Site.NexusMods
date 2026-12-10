using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using System;

namespace BUTR.Site.NexusMods.Server.Utils.Logging;

internal sealed class SyncLoggingHttpMessageHandlerBuilderFilter : IHttpMessageHandlerBuilderFilter
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly IOptionsMonitor<HttpClientFactoryOptions> _optionsMonitor;

    public SyncLoggingHttpMessageHandlerBuilderFilter(ILoggerFactory loggerFactory, IOptionsMonitor<HttpClientFactoryOptions> optionsMonitor)
    {
        _loggerFactory = loggerFactory;
        _optionsMonitor = optionsMonitor;
    }

    public Action<HttpMessageHandlerBuilder> Configure(Action<HttpMessageHandlerBuilder> next)
    {
        return (builder) =>
        {
            // Other configuration runs first so the logging handlers decorate the finished pipeline.
            next(builder);

            var loggerName = !string.IsNullOrEmpty(builder.Name) ? builder.Name : "Default";

            // Logger names mirror HttpClient's so the messages appear to come from it, with the client name included
            // for per-client filtering.
            var outerLogger = _loggerFactory.CreateLogger($"System.Net.Http.HttpClient.{loggerName}.LogicalSyncHandler");
            var innerLogger = _loggerFactory.CreateLogger($"System.Net.Http.HttpClient.{loggerName}.ClientSyncHandler");

            var options = _optionsMonitor.Get(builder.Name);

            // The 'scope' handler goes first so it can surround everything.
            builder.AdditionalHandlers.Insert(0, new SyncLoggingScopeHttpMessageHandler(outerLogger, options));

            // This handler is last so it logs the request after service discovery and security have run.
            builder.AdditionalHandlers.Add(new SyncLoggingHttpMessageHandler(innerLogger, options));
        };
    }
}