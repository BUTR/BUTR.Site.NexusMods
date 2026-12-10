# Deploy the backend containers

The backend ships as two container images built by `.github/workflows/backend-docker.yml` using the repository root as the build context:

- **Server (`ghcr.io/butr/sitenexusmods3`)**, built from `src/BUTR.Site.NexusMods.Server/Dockerfile`.
- **[Parsing service](#parsing-service) (`ghcr.io/butr/sitenexusmods3-parsing`)**, built from `src/BUTR.Site.NexusMods.Parsing.Service/Dockerfile`.

## Contents

- [Server image](#server-image)
- [Configuration](#configuration)
  - [Required settings](#required-settings)
  - [Optional settings](#optional-settings)
- [Running the server](#running-the-server)
- [Parsing service](#parsing-service)
- [Runtime tuning](#runtime-tuning)
- [Health probes](#health-probes)
- [Outbound proxy and extra CA certificates](#outbound-proxy-and-extra-ca-certificates)

## Server image

| Property | Value |
| --- | --- |
| Base | `mcr.microsoft.com/dotnet/aspnet:<patch>-noble-chiseled`, pinned by tag and digest (Ubuntu 24.04 chiseled: no shell, no package manager, no ICU, no tzdata) |
| User | `app`, UID/GID `1654` (provided by the base image) |
| Port | `8080/tcp` (HTTP, configured via `ASPNETCORE_HTTP_PORTS=8080` in the base image) |
| Entrypoint | `dotnet BUTR.Site.NexusMods.Server.dll`, working directory `/app` |
| App files | `/app`, owned by root and read-only for the `app` user |
| Writable paths needed | `/tmp` only (mount a tmpfs). Optional state volume at `/var/lib/butr` (owned by UID 1654) for persisting the Steam refresh token |
| Platforms | `linux/amd64`, `linux/arm64` |
| Code | ReadyToRun (precompiled for the target architecture), framework-dependent, using Server GC with DATAS (see [Runtime tuning](#runtime-tuning)) |
| Tags | `latest` and `sha-<full commit sha>`. The GitVersion version is stored in the `org.opencontainers.image.version` label and assembly version |
| Attestations | SBOM and SLSA provenance (`mode=max`), attached to the image index by BuildKit |

`/.dockerignore` excludes `appsettings.Development*.json`, `*.sqlite3`, `steam-refresh-token*`, source code, and NuGet configuration from the build context, and only the publish output is copied into the final stage.

The server runs in .NET globalization-invariant mode because it performs no culture-specific formatting and NodaTime bundles its own time zone database. If a future feature requires ICU or system time zones, switch the final stage to the `-noble-chiseled-extra` base image variant (about 40 MB larger).

### Build locally

Run from the repository root with Docker or Podman:

```sh
podman build -f src/BUTR.Site.NexusMods.Server/Dockerfile \
  --build-arg VERSION=3.0.0-local --build-arg REVISION="$(git rev-parse HEAD)" \
  -t sitenexusmods3:local .
```

`VERSION` and `REVISION` are optional; omitting them leaves the assembly version at `0.0.0`. Because the build context excludes `.git`, the Dockerfile disables GitVersion and expects CI to compute and pass the version in.

## Configuration

The server loads configuration in the following order, with later sources overriding earlier ones:

1. `appsettings.json` inside the image
2. `appsettings.{ASPNETCORE_ENVIRONMENT}.json`, if present
3. Environment variables

Environment variables use double underscores (`__`) for nested keys and numeric indices for arrays. For example, `Email:Host` maps to `Email__Host`, and array entries use `Cors__AllowedOrigins__0`.

Before touching the database, the server validates every required configuration section. If any setting is missing or invalid, the container exits with code `1` and logs a fatal error naming each offending configuration key and its environment variable:

```text
[FTL] Application terminated unexpectedly
Microsoft.Extensions.Options.OptionsValidationException: Required configuration section 'Email' is missing (appsettings section or 'Email__*' environment variables); Email:Host (env Email__Host): 'Host' must not be empty.; ...
```

### Required settings

| Key (environment variable) | Notes |
| --- | --- |
| `ConnectionStrings__Main` | Npgsql connection string for writes and migrations, e.g., `Host=db;Port=5432;Database=site;Username=site;Password=...` |
| `ConnectionStrings__Replica` | Npgsql connection string for reads. Reuse the `Main` value when no read replica is configured |
| `CrashReporter__Username`, `CrashReporter__Password` | Credentials for crash report storage. `CrashReporter__Endpoint` defaults to `https://report.butr.link/` |
| `NexusMods__ApiKey` | Server-side Nexus Mods API key |
| `NexusModsUsers__ClientId`, `NexusModsUsers__RedirectUri` | Nexus Mods OAuth2 client for user sign-in. Set the redirect URI to the frontend's `/oauth-callback` |
| `SteamAPI__APIKey`, `SteamAPI__Realm`, `SteamAPI__RedirectUri` | Steam Web API key and OpenID realm and return URL (absolute URLs) |
| `Discord__ClientId`, `Discord__ClientSecret`, `Discord__RedirectUri` | Discord OAuth2 client. `Discord__BotToken` is not validated at startup, but linked roles and DM notifications require it |
| `GitHub__ClientId`, `GitHub__ClientSecret`, `GitHub__RedirectUri` | GitHub OAuth app. `GitHub__WebhookSecret` is optional; when unset, the GitHub webhook endpoint returns 404 and `"fixes fp:"` auto-resolve is disabled |
| `Email__Host` | SMTP host. Account registration requires email confirmation, so this must point to a working mail server |
| `Email__FromAddress`, `Email__FromName` | Sender address and display name for confirmation and notification emails |
| `Email__SiteBaseUrl` | Absolute frontend URL used in email links, e.g., `https://butr.github.io` |
| `Email__Port`, `Email__Username`, `Email__Password` | Optional; defaults to port `587` with no authentication |
| `Email__Security` | Optional; defaults to `StartTls`. Also accepts `SslOnConnect` (implicit TLS, typically port 465) or `None` (plain SMTP, intended only for a local mail sink). For backward compatibility, `Email__UseStartTls=false` maps to `SslOnConnect` when `Email__Security` is unset |

### Optional settings

| Section | Notes |
| --- | --- |
| `SteamDepot` | Setting both `Username` and `Password` (either both or neither) enables Steam Workshop downloads. `RefreshTokenPath` persists the Steam login token across restarts and must reside on a writable volume. `LoginId` separates sessions when multiple deployments share one account |
| `Eventing` | Webhook delivery limits; defaults are defined in `appsettings.json` |
| `Oltp`, `Cors`, `ForwardedHeaders` | OpenTelemetry export, browser origins, and trusted proxies; see [configuration.md](configuration.md). **Required behind a reverse proxy:** configure `ForwardedHeaders__KnownNetworks__0` (and `ForwardLimit` for multiple proxy hops), otherwise all clients share the proxy's rate-limit bucket. The server logs an error on the first request with an unusable `X-Forwarded-For` header |
| `ASPNETCORE_HTTP_PORTS` | Listening port (`8080` by default). A `Kestrel:Endpoints` section in a mounted config file takes precedence |
| `Parsing` | `Endpoint`: base URL of the [parsing service](#parsing-service), e.g., `http://parsing:8080/`. When unset, the server downloads and parses mod files in-process and logs a startup warning outside `Development`. `Timeout`: per-call timeout (`00:12:00` by default); keep it above the service's `RequestTimeout` so the service times out and responds before the server cancels the request. `MaxConcurrentRequests`: concurrent in-flight calls (`4` by default); keep it at or below the service's `MaxConcurrentRequests` |

ASP.NET Core Data Protection secures authentication tokens instead of JWT signing keys, so the server does not read the `Jwt` section. Remove any obsolete `Jwt__*` variables from existing deployments.

## Running the server

```sh
podman run -d --name sitenexusmods2 -p 8080:8080 \
  --read-only --tmpfs /tmp:rw,noexec,nosuid,nodev,size=64m \
  --cap-drop=ALL --security-opt no-new-privileges \
  --env-file sitenexusmods2.env \
  ghcr.io/butr/sitenexusmods3:latest
```

Operational notes for running the server container:

- **Read-only root filesystem:** `--read-only` is supported because the server writes only to `/tmp` (for ASP.NET Core request buffering and .NET diagnostic sockets) and sends logs to stdout.
- **Data Protection keys:** Keys are stored in PostgreSQL (`DataProtectionKeys` table) so sign-in tokens and encrypted integration settings survive container replacement. Because these keys are stored unencrypted at rest, protect database access and backups accordingly.
- **Database migrations:** On startup, the server applies pending EF Core migrations to `ConnectionStrings:Main` while holding a lock on the migrations history table, and then starts listening for HTTP requests.
- **Steam refresh token persistence:** The container runs as UID `1654`. To preserve the Steam refresh token across restarts, mount a writable volume at `/var/lib/butr`:

  ```sh
  podman run ... -v sitenexusmods2-state:/var/lib/butr \
    -e SteamDepot__RefreshTokenPath=/var/lib/butr/steam-refresh-token.txt ...
  ```

  A new named volume inherits ownership from the image directory (UID `1654`). A host bind mount must be writable by UID `1654` (`chown 1654:1654 <dir>`, or Podman's `:U` mount option). Without `RefreshTokenPath`, the server keeps the token in memory and re-authenticates with the password on every restart.
- **Harmless Kerberos warning:** You may see `Cannot load library libgssapi_krb5.so.2` on stderr during startup because the chiseled base image omits Kerberos libraries. This message is harmless unless PostgreSQL requires GSSAPI authentication, which this application does not use.

### Mounting a configuration file

Instead of passing settings solely through environment variables, you can bind-mount a JSON configuration file read-only at `/app/appsettings.{ASPNETCORE_ENVIRONMENT}.json` while keeping the root filesystem read-only:

```sh
podman run ... -e ASPNETCORE_ENVIRONMENT=Production \
  -v ./appsettings.Production.json:/app/appsettings.Production.json:ro ...
```

Environment variables still take precedence over values in the mounted file.

### Docker Compose and Swarm

```yaml
services:
  api:
    image: ghcr.io/butr/sitenexusmods3:latest
    read_only: true
    tmpfs:
      - /tmp:rw,noexec,nosuid,nodev,size=64m
    cap_drop: [ALL]
    security_opt: [no-new-privileges:true]
    env_file: sitenexusmods2.env
    # The proxy must target port 8080. The old image listened on 80.
```

## Parsing service

Mod indexing jobs download and parse untrusted archives and depot files uploaded by third parties (zip/7z/rar archives, XML, JSON, .NET assemblies, and `.tmod` files). Crash reports are likewise untrusted input (JSON, plus HTML for version 12 and older) submitted by game clients or directly through the public analyzer endpoint. Isolating this parsing work prevents a bug in a parser from accessing the server's database credentials or API keys.

The parsing service (`src/BUTR.Site.NexusMods.Parsing.Service`, image `ghcr.io/butr/sitenexusmods3-parsing`) runs these parsers in a separate container that holds no secrets, has no database access, and accepts inbound traffic only from the server. Despite its name, it handles both mod files and crash reports.

### How work is split

- **Mod files:** The server still calls the Nexus Mods API and authenticates with Steam. It sends the parsing service signed download URLs, or a Steam depot ID, manifest ID, short-lived manifest request code (expiring within minutes), and depot key. The service downloads and parses the bytes, then returns the extracted manifests for the server to validate and store.
- **Crash reports:** The server retains crash reporter credentials, downloads the raw report, and sends it to `POST /parse/crash-report?version=N` as raw UTF-8 text. The service enforces the size cap, strips NUL characters, runs the parser for that version, and returns plain structured data (IDs, metadata, exception chain, modules, and module manifest JSON). The server validates the response and builds the database rows. See [crash-reports.md](crash-reports.md#parsing-in-the-parsing-service).
- **HTTP interface:** The service exposes `POST /parse/nexusmods`, `POST /parse/steam-workshop`, `POST /parse/crash-report`, and `GET /health/live` with no authentication. Network policy must restrict access to the server container alone.

**`Parsing__Endpoint` is optional.** When unset, the server runs the same parsing library and crash report parsers in-process and logs `No parsing service is configured` on startup outside `Development`. Once the service container is running, point the server to it:

```sh
-e Parsing__Endpoint=http://parsing:8080/
```

> **Proxy note:** If the server sets `HTTP_PROXY` or `HTTPS_PROXY`, add the parsing service's hostname to the server's `NO_PROXY`. Otherwise, calls to the service pass through the proxy, so a parsing container crash surfaces as a proxy `502` ("service unavailable") and halts every job on the same file.

### Failure handling and concurrency

The server connects with a 10-second connect timeout so an unreachable host is detected quickly. For mod file parsing, it handles responses and transport errors as follows:

| Condition | Server behavior |
| --- | --- |
| Connection failure (refused, DNS, connect timeout, TLS, or proxy tunnel error), or an HTTP `5xx`, `408`, or `429` response | Marks the service unavailable and stops the entire run (for both Nexus Mods and Steam). Nothing is recorded for the current file, no attempt is counted, and no further provider API calls are made |
| Connection drops after sending the request (e.g., the service is OOM-killed mid-parse), or the response body is truncated while reading | Polls `/health/live` every 2 seconds for up to 2 minutes, then retries that single request once (only one such recovery retry runs at a time per server process). If the retry also drops, the file fails and counts as an attempt (files are abandoned after 3 attempts). If `/health/live` does not respond within 2 minutes, the service is treated as unavailable |
| The server's `Parsing:Timeout` elapses, or the service returns a `4xx` status, a response larger than 64 MB, or an invalid payload | Marks the file as failed and counts an attempt without retrying |

The parsing service reports unexpected file-read exceptions and per-file `RequestTimeout` expirations as normal file failures (HTTP `200` with status `Failed`), so `5xx` responses always indicate infrastructure problems rather than malformed input. Unparseable crash reports also return `200` with status `Failed`, while unsupported report versions return `200` with `UnhandledVersion`.

Crash report calls follow the same transport rules, with two caller-specific differences:

| Caller | Behavior |
| --- | --- |
| Ingest jobs | Uses dedicated concurrency slots (`Parsing__MaxConcurrentCrashReportRequests`, default `2`) and timeout (`Parsing__CrashReportTimeout`, default 2 minutes). An unavailable service aborts the batch without writing changes; a report whose call drops twice, exceeds the timeout, or returns `Failed` is recorded as `Failed` and retried with standard backoff up to 8 attempts (see [crash-reports.md](crash-reports.md#failure-handling)) |
| Anonymous analyzer endpoint | Never waits for a slot and never retries. If no slot is free (`Parsing__MaxConcurrentDiagnosticsRequests`, default `2`), or on any connection error, `5xx`/`408`/`429`, dropped connection, or `Parsing__DiagnosticsTimeout` expiration (default 30 seconds), the endpoint immediately returns HTTP `503` (Problem Details) with `Retry-After: 30` |

Across all jobs and tenants in a single server process, the server caps in-flight mod-parsing calls at `Parsing__MaxConcurrentRequests` (default `4`, must be greater than `0`). Time spent waiting for a local slot does not count toward `Parsing:Timeout`. Keep this value at or below the service's `ParsingService__MaxConcurrentRequests`: if the service cannot queue a request, it returns `503`, which stops the run.

### Parsing service image

Like the server image, the parsing service runs as UID `1654`, keeps root-owned read-only binaries in `/app`, targets `linux/amd64` and `linux/arm64`, and ships with the same tags and attestations. Key differences:

| Property | Value |
| --- | --- |
| Code | Native AOT: a single self-contained native executable with no .NET runtime or JIT. Built with the `-aot` variant of the server's pinned SDK; `arm64` builds cross-compile on the `amd64` builder (installing the cross-compilation toolchain only when the target architecture differs) |
| Base | `mcr.microsoft.com/dotnet/runtime-deps:<patch>-resolute-chiseled`, pinned by tag and digest (Ubuntu 26.04, matching the SDK stage because a native binary requires the same or newer glibc it was linked against) |
| Size and footprint | About 43 MB (compared to ~154 MB for a ReadyToRun `aspnet` image). Starts in about 0.1 s and idles at about 32 MB |
| Entrypoint | `/app/BUTR.Site.NexusMods.Parsing.Service` |
| Port | `8080/tcp`, configured via `Kestrel:Endpoints:Http:Url` in `appsettings.json` (override with `Kestrel__Endpoints__Http__Url`) |
| Writable paths needed | `/tmp` only; no state volume |
| Configuration | Reads only `ParsingService` and `Serilog:MinimumLevel:Default`. Because the logger is configured in code, all other `Serilog` keys are ignored. Do not pass the server's environment file or secrets to this container |
| SteamKit2 | Uses a project-level override of `4.0.0-beta.2`, because `3.5.0` decodes depot manifests via protobuf-net's reflection model, which fails under Native AOT. The server stays on the central `3.5.0` package because the beta changed CM connection and logon code; the parsing service only decodes manifests and chunks and does not hold a Steam session |

Build locally from the repository root:

```sh
podman build -f src/BUTR.Site.NexusMods.Parsing.Service/Dockerfile \
  --build-arg VERSION=3.0.0-local --build-arg REVISION="$(git rev-parse HEAD)" \
  -t sitenexusmods3-parsing:local .
```

### Parsing service settings

| Key (environment variable) | Default | Meaning |
| --- | --- | --- |
| `ParsingService__MaxConcurrentRequests` | `4` | Maximum mod files parsed concurrently |
| `ParsingService__QueueLimit` | `16` | Maximum queued mod file requests waiting for a slot. Beyond this limit, the service returns `503`, which stops the server's run. When the server's `Parsing__MaxConcurrentRequests` is at or below the service's limit, the queue stays unused |
| `ParsingService__RequestTimeout` | `00:10:00` | Per-file timeout. Exceeding it returns a failed file (`TimeoutException`) rather than a service error |
| `ParsingService__MaxConcurrentCrashReportRequests` | `4` | Maximum crash reports parsed concurrently. Kept separate from mod file slots so neither workload starves the other. Set at or above the sum of the server's `MaxConcurrentCrashReportRequests` and `MaxConcurrentDiagnosticsRequests` |
| `ParsingService__CrashReportQueueLimit` | `8` | Maximum queued crash reports waiting for a slot. Beyond this limit, the service returns `503`, which stops the ingest batch and causes the analyzer endpoint to return `503` |
| `ParsingService__CrashReportTimeout` | `00:01:00` | Per-report timeout. Exceeding it returns a failed report (`TimeoutException`). Keep this below the server's `Parsing__CrashReportTimeout` (2 minutes) so the service times out and responds before the server cancels the call |
| `Serilog__MinimumLevel__Default` | `Information` | Setting `Debug` logs each download by host and path (signed query strings are never logged). `Microsoft.*` stays at `Warning` and `Microsoft.Hosting.Lifetime` stays at `Information` |

### Resource limits and restarts

**Memory limits and sizing:** Container memory limits turn decompression bombs into isolated per-file failures instead of host exhaustion. When the kernel OOM-kills the service, every in-flight request drops and the server retries them one at a time after recovery, so only the offending file fails on its own.

Size the memory limit for peak concurrent parses and adjust based on observed usage:

- **Mod files:** Plan for `MaxConcurrentRequests` (`4`) parses running concurrently. A Steam depot manifest can consume up to 128 MB in memory, and a BepInEx assembly up to about 2 x 64 MB.
- **Crash reports (JSON):** Measured on the Native AOT `linux/amd64` image under `--memory 1g` (each case in a fresh container, ~34 MB idle), an 8 MiB JSON report (v13, v14, or v14 with 8,000 modules) peaked at 95-150 MB RSS for a single parse and 220-270 MB for four concurrent parses. Each JSON report allocates roughly 50-60 MB across raw bytes, the largest text in the model and exception text, and the response payload.
- **Crash reports (legacy HTML, version 12 and older):** Because the upstream HTML parser copies the full report multiple times, peak RSS reached about 280 MB for one report and 730-780 MB for four concurrently, approaching the GC's default 75% container memory cap. If a report hits an out-of-memory error inside the process, it is returned as a failed report so the server counts an attempt and retries later.
- **GC mode and recommended minimum:** Server and workstation GC (with or without `GCConserveMemory`) measured within noise of each other, so the image keeps the default. With default concurrency (at most 2 ingest and 2 analyzer crash reports at once), allocate at least **1 GiB** of memory, or **2 GiB** when mod files and large crash reports are parsed simultaneously.

**Request body limits:** The service enforces a 256 KB body limit on mod file endpoints and an 8 MiB limit on `/parse/crash-report` (matching the server's own download and upload cap). Larger requests receive HTTP `413`.

**CPU limits:** Always set a CPU limit. Cancellation and timeouts are checked between discrete parsing steps (between archive entries, depot files and chunks, and crash report stages and modules). A single call into a third-party parser that spins without returning cannot be interrupted, so a CPU cap is the only protection against host CPU starvation.

**Restart policy:** Configure automatic restarts (`--restart=always` or Swarm's `deploy.restart_policy`) so the container recovers automatically after an OOM kill. While it is down, the server stops its active runs and retries on the next schedule.

### Running the parsing service

```sh
podman run -d --name parsing --network parsing --restart=always \
  --read-only --tmpfs /tmp:rw,noexec,nosuid,nodev,size=64m \
  --cap-drop=ALL --security-opt no-new-privileges \
  --memory 1g --cpus 1 --pids-limit 256 \
  -e HTTPS_PROXY=http://egress-proxy:3128 -e HTTP_PROXY=http://egress-proxy:3128 \
  ghcr.io/butr/sitenexusmods3-parsing:latest
```

Do not set `NO_PROXY` on the parsing service: every outbound download must pass through the egress proxy.

### Network isolation and outbound allowlist

Because the parsing service fetches any `https` URL it is given, attach it only to an internal network shared with the server and an egress proxy. Configure the proxy as its sole route to the internet and restrict `CONNECT` targets to known download hosts:

- **Nexus Mods CDN:** The server passes links returned by the Nexus Mods API, prioritizing hosts containing `cf-files` (currently `cf-files.nexusmods.com`). Mirrors and `download-repacked` links may use additional hosts. **Collect actual hostnames before locking down the allowlist:** run the proxy with logging enabled and no host filter for a few days of indexing jobs, then extract the `CONNECT` hostnames from its access log.
- **Steam content servers:** `*.steamcontent.com` and `steampipe.akamaized.net`. Because the server forwards only HTTPS hosts from Steam's server list, verify these against your proxy access log as well.

Example Squid allowlist:

```text
http_port 3128
acl download_hosts dstdomain cf-files.nexusmods.com .steamcontent.com steampipe.akamaized.net
acl SSL_ports port 443
http_access deny CONNECT !SSL_ports
http_access allow CONNECT download_hosts
http_access deny all
```

Because Squid tunnels TLS via `CONNECT`, it does not require a custom CA; the parsing service validates upstream certificates directly. See [Outbound proxy and extra CA certificates](#outbound-proxy-and-extra-ca-certificates) for proxy environment variable details.

### Compose and Swarm stack

**The production stack file lives on the host (`/deploy/sitenexusmods3/docker-compose.yml`), not in this repository.** The deploy workflow pulls the parsing service image, but an operator must add the `parsing` service, internal networks, and `Parsing__Endpoint` to the host stack file; until then, the server continues parsing in-process.

```yaml
services:
  api:
    # ... as above, plus:
    environment:
      Parsing__Endpoint: http://parsing:8080/
      # If the server uses a proxy, required: NO_PROXY: parsing,<existing entries>
    networks: [default, parsing]

  parsing:
    image: ghcr.io/butr/sitenexusmods3-parsing:latest
    read_only: true
    volumes:
      - type: tmpfs
        target: /tmp
        tmpfs: { size: 67108864 }
    cap_drop: [ALL]
    security_opt: [no-new-privileges:true]
    # No env_file, no secrets: nothing from the server's configuration.
    environment:
      HTTPS_PROXY: http://egress-proxy:3128
      HTTP_PROXY: http://egress-proxy:3128
    networks: [parsing]
    deploy:
      restart_policy: { condition: any }   # back after an OOM kill
      resources:
        limits: { memory: 1G, cpus: "1.0", pids: 256 }

  egress-proxy:
    image: ubuntu/squid:latest
    volumes:
      - ./squid.conf:/etc/squid/squid.conf:ro
    networks: [parsing, egress]

networks:
  parsing:
    driver: overlay   # bridge under plain Compose
    internal: true    # no route out; only egress-proxy has one
  egress:
    driver: overlay
```

Check `docker stack deploy` output for `Ignoring unsupported options:`. Older Docker engines ignore `security_opt` and `cap_drop` under Swarm, meaning listed options are not enforced. The long-form `tmpfs` volume syntax shown above works in both Swarm and Compose, unlike the short `tmpfs:` key.

## Runtime tuning

The server image is tuned for a single long-running instance, prioritizing stability and throughput over minimal memory footprint (the parsing service uses Native AOT instead; see [Parsing service image](#parsing-service-image)):

- **ReadyToRun with tiered compilation:** Publishing with ReadyToRun reduces startup JIT work so the server boots and serves initial requests faster, while tiered compilation continues optimizing hot methods at runtime.
- **Server GC with DATAS:** The server keeps the ASP.NET Core default, favoring throughput under concurrent load.
- **Why not self-contained composite ReadyToRun:** Testing a self-contained composite ReadyToRun build on `runtime-deps` reduced startup time by ~0.25 s, but increased image size by ~70 MB and memory use by ~40 MB, and would require rebuilding the application for every .NET runtime security patch rather than bumping the base image.

`DOTNET_*` environment variables override `runtimeconfig.json` and can be set in your Compose file:

| Setting | Effect and trade-off |
| --- | --- |
| `DOTNET_gcServer=0` | Switches to Workstation (concurrent) GC. Cut committed GC memory roughly in half in testing (46 MB vs. 96 MB) with no visible latency impact on light loads, but can reduce throughput on multi-core hosts under heavy concurrency |
| `DOTNET_GCDynamicAdaptationMode=0` | Do not set. Disabling DATAS under Server GC more than doubled memory usage in testing |
| `deploy.resources.limits.memory` (Compose) | Sets the container memory cap. The GC treats this cap as machine memory and limits the GC heap to 75% of it by default; exceeding the cap with native memory causes the kernel to OOM-kill the container |
| `DOTNET_GCHeapHardLimitPercent`, `DOTNET_GCHeapHardLimit` | Enforces a stricter GC heap limit. Values are **hexadecimal** (`0x32` for 50%, `0x20000000` for 512 MiB). Size these from observed production heap usage; hitting the limit throws `OutOfMemoryException` |
| `DOTNET_GCConserveMemory=1`..`9` | Compacts the heap more aggressively to save memory at the cost of higher GC CPU usage. Had minimal effect at this application's heap size |
| `deploy.resources.limits.cpus` (Compose) | Controls the CPU count visible to the container, which determines the number of Server GC heaps |
| `DOTNET_TieredPGO=0` | Disables dynamic profile-guided optimization. Reduced memory by ~30 MB in testing, though long-running hot paths may run slower in ways short tests do not capture |
| `DOTNET_EnableWriteXorExecute=0` | Disables W^X protection for JIT-compiled code. Improved cold start by ~0.4 s with no memory change, at the cost of removing a security hardening |

## Health probes

| Endpoint | Meaning |
| --- | --- |
| `GET /health/live` | Returns `200 Healthy` while the process serves HTTP; checks no external dependencies |
| `GET /health/ready` | Returns `200 Healthy` when PostgreSQL responds, or `503 Unhealthy` otherwise |

The parsing service exposes only `GET /health/live` (returning `200` while serving HTTP).

Both server health endpoints are anonymous and do not require a `Tenant` header. Because the chiseled images contain no shell or HTTP client, they define no `HEALTHCHECK` instruction and cannot run Docker/Swarm `healthcheck:` commands inside the container. Configure external HTTP probes from your orchestrator or reverse proxy instead (such as Kubernetes `httpGet`, Traefik or Caddy health checks, or an external monitor).

## Outbound proxy and extra CA certificates

Outbound HTTP requests honor `HTTP_PROXY`, `HTTPS_PROXY`, and `NO_PROXY`. Because chiseled images do not include `update-ca-certificates`, .NET loads trusted root certificates from the file specified by `SSL_CERT_FILE` and from all files in the colon-separated directories listed in `SSL_CERT_DIR`.

To trust an internal proxy CA, mount the PEM certificate and append its directory to `SSL_CERT_DIR` while keeping the system certificate store in the list:

```sh
podman run ... \
  -v ./proxy-ca.pem:/run/certs/proxy-ca.pem:ro \
  -e SSL_CERT_DIR=/etc/ssl/certs:/run/certs \
  -e HTTPS_PROXY=http://proxy:8080 -e HTTP_PROXY=http://proxy:8080 -e NO_PROXY=db,localhost,127.0.0.1 ...
```

Alternatively, mount the PEM file directly into `/etc/ssl/certs/` (for example, `-v ./proxy-ca.pem:/etc/ssl/certs/proxy-ca.pem:ro`), which requires no extra environment variables. Always mount only the CA certificate, never the proxy's private key.
