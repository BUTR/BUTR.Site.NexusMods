# Server configuration: telemetry, CORS, parsing, and proxies

All configuration sections in this document are optional. If a section is omitted, the corresponding feature stays disabled; if a value is malformed, the server fails fast at startup with an options-validation error.

Settings can be provided through any standard ASP.NET Core configuration source, such as `appsettings.{Environment}.json` or environment variables using `__` as the hierarchy separator (for example, `Cors__AllowedOrigins__0`). For a complete template of every section, see [`src/BUTR.Site.NexusMods.Server/appsettings.Development.example.json`](../src/BUTR.Site.NexusMods.Server/appsettings.Development.example.json). Required settings and container deployment instructions are covered in [deployment.md](deployment.md).

## `Oltp`: OpenTelemetry export

The section name is intentionally spelled `Oltp` rather than `Otlp` for backwards compatibility with existing deployments.

| Key | Default | Description |
| --- | --- | --- |
| `TracingEndpoint` | unset | Exports traces for ASP.NET Core, `HttpClient`, EF Core, Npgsql, gRPC clients, and Quartz. |
| `MetricsEndpoint` | unset | Exports metrics for ASP.NET Core, `HttpClient`, process, runtime, and Npgsql. |
| `LoggingEndpoint` | unset | Exports logs via OpenTelemetry while keeping Serilog's configured sinks active. |
| `TracingProtocol`, `MetricsProtocol`, `LoggingProtocol` | `Grpc` | Export protocol: `Grpc` or `HttpProtobuf`. |

Each signal is exported only when its endpoint is set to a non-empty, absolute `http` or `https` URL:

- **`Grpc`**: Provide the collector's base address (for example, `http://otel-collector:4317`).
- **`HttpProtobuf`**: Provide the full signal URL, including the path (for example, `http://otel-collector:4318/v1/traces`, `/v1/metrics`, or `/v1/logs`).

Exported telemetry includes the following OpenTelemetry resource attributes:

- `service.name`: Application name
- `service.namespace`: Environment name (for example, `Production`)
- `service.version`: Assembly version
- `service.instance.id`: Machine name
- Container ID (added automatically when running in a container)

Traces use the SDK's default parent-based, always-on sampler. Metrics export every 60 seconds, while traces and logs batch and flush every 5 seconds.

```json
"Oltp": {
  "TracingEndpoint": "http://otel-collector:4318/v1/traces",
  "TracingProtocol": "HttpProtobuf",
  "MetricsEndpoint": "http://otel-collector:4318/v1/metrics",
  "MetricsProtocol": "HttpProtobuf",
  "LoggingEndpoint": "http://otel-collector:4318/v1/logs",
  "LoggingProtocol": "HttpProtobuf"
}
```

## `Cors`: cross-origin frontend

| Key | Default | Description |
| --- | --- | --- |
| `AllowedOrigins` | `[]` | Browser origins allowed to call the API (for example, `https://butr.github.io`). |

Specify origins as `scheme://host[:port]` with no path or trailing slash. When `AllowedOrigins` is empty, the server allows any origin in `Development` and sends no CORS headers in all other environments.

The CORS policy permits any HTTP method and the `Authorization`, `Content-Type`, `Tenant`, `X-Api-Key`, and `Mcp-Protocol-Version` request headers. It exposes the `Authentication-Refresh` response header and caches preflight responses for one hour. Cookies and browser credentials are disabled because the API authenticates via bearer tokens and API keys.

```json
"Cors": {
  "AllowedOrigins": [ "https://butr.github.io" ]
}
```

## `Parsing`: parsing service

| Key | Default | Description |
| --- | --- | --- |
| `Endpoint` | unset | Base URL of the parsing service (for example, `http://parsing:8080/`). Must be an absolute URI. |
| `Timeout` | `00:12:00` | Per-request timeout for mod parsing calls. Must be positive. Keep this above the service's `ParsingService:RequestTimeout` (`00:10:00`) so the service times out and responds first. Wait time for a `MaxConcurrentRequests` slot is excluded; once the timeout elapses, the file fails and counts as an attempt. |
| `MaxConcurrentRequests` | `4` | Maximum concurrent mod-parsing calls from this server process across all jobs and tenants. Must be greater than 0 and at or below the service's `ParsingService:MaxConcurrentRequests` (when the service queue fills, it returns `503`, halting the job run). |
| `CrashReportTimeout` | `00:02:00` | Per-request timeout for crash report ingestion jobs. Must be positive. On timeout, the report is marked failed and counts as an attempt with no immediate retry. |
| `DiagnosticsTimeout` | `00:00:30` | Per-request timeout for the anonymous crash report analyzer endpoint. Must be positive. Returns `503` on timeout. |
| `MaxConcurrentCrashReportRequests` | `2` | Maximum concurrent crash report ingest calls from this process (separate from mod file and analyzer slots). Must be greater than 0. |
| `MaxConcurrentDiagnosticsRequests` | `2` | Maximum concurrent analyzer calls from this process. Must be greater than 0. When all slots are busy, the analyzer returns `503` immediately instead of queuing. Keep `MaxConcurrentCrashReportRequests + MaxConcurrentDiagnosticsRequests` at or below `ParsingService:MaxConcurrentCrashReportRequests`. |

When `Endpoint` is unset, the server downloads and parses Nexus Mods files, Steam Workshop items, and crash reports in-process, logging a startup warning outside `Development`. When `Endpoint` is set, connection attempts time out after 10 seconds; if the service is unreachable or returns `5xx`, `408`, or `429`, the active job run halts without consuming a retry attempt, and the crash report analyzer returns `503`.

Because the parsing service is compiled with Native AOT, it reads only `MinimumLevel:Default` from the `Serilog` section. See [deployment.md](deployment.md#parsing-service) for the service's own settings, failure handling, network topology, and outbound allowlist.

```json
"Parsing": {
  "Endpoint": "http://parsing:8080/",
  "MaxConcurrentRequests": 4
}
```

## `ForwardedHeaders`: trusted reverse proxies

The server honors `X-Forwarded-For` and `X-Forwarded-Proto` only from trusted proxies. By default, only loopback addresses (`127.0.0.0/8`, `::1`) are trusted. Behind an untrusted reverse proxy, all anonymous callers appear to share the proxy's IP address and compete for a single rate-limit bucket.

| Key | Default | Description |
| --- | --- | --- |
| `KnownProxies` | `[]` | Additional trusted proxy IP addresses (appended to loopback defaults). |
| `KnownNetworks` | `[]` | Trusted proxy CIDR ranges (for example, `10.0.0.0/8`), with no host bits set. |
| `ForwardLimit` | `1` | Number of `X-Forwarded-For` entries to process. Set this to the number of trusted hops (for example, `2` for a CDN in front of an ingress) and trust the addresses of all hops. |

```json
"ForwardedHeaders": {
  "KnownNetworks": [ "10.0.0.0/8" ],
  "ForwardLimit": 1
}
```
