---
name: live-test
description: Run the BUTR.Site.NexusMods server end to end on a local throwaway stack (Postgres, mail sink, and a proxy that fakes Nexus Mods, Steam, Discord, GitHub, GOG and the crash reporter), then drive it over HTTP, in a browser, or against real Steam. Use when asked to verify a backend or frontend change "for real", reproduce a bug against a running server, check review findings end to end, or exercise jobs, webhooks, notifications, sign-in or crash-report ingest without touching production or the remote dev database.
---

# Live test stack

A local, disposable copy of the backend: the server you just built, a fresh Postgres, and a mitmproxy through which every outbound call goes. Known third parties are answered by `mocks/mocks.py`; any other host gets a 503, so a test cannot reach a real service by accident. The server's secrets are dummies (`config/appsettings.LiveTest.json`).

**Never point tests at `src/BUTR.Site.NexusMods.Server/appsettings.Development.json`.** It connects to a remote database with real credentials. `up` deletes the copy that `dotnet publish` places in the output.

## Requirements

Podman or Docker (Podman on WSL works; set `LIVETEST_ENGINE` to force one), the .NET SDK from `global.json`, Python 3.9+, and bash (Git Bash on Windows).

## Commands

All from the repository root:

```bash
bash .claude/skills/live-test/scripts/livetest.sh up            # publish the server, start the stack, wait for it (add --no-build to reuse the last publish)
bash .claude/skills/live-test/scripts/livetest.sh test          # run every suite in tests/ (each resets the stack first)
bash .claude/skills/live-test/scripts/livetest.sh test crashreports security
bash .claude/skills/live-test/scripts/livetest.sh reset         # empty migrated database, cleared mock state, server restarted
bash .claude/skills/live-test/scripts/livetest.sh psql "SELECT count(*) FROM crash_report.crash_report"
bash .claude/skills/live-test/scripts/livetest.sh logs 200      # server log tail
bash .claude/skills/live-test/scripts/livetest.sh parse-logs 200  # parsing service log tail (when it runs, see below)
bash .claude/skills/live-test/scripts/livetest.sh browser       # Chrome/Edge with devtools on :9222 and a throwaway profile
bash .claude/skills/live-test/scripts/livetest.sh down          # remove containers, network, browser profile and .livetest/
```

Production image: build it (`podman build -f src/BUTR.Site.NexusMods.Server/Dockerfile -t localhost/butr/sitenexusmods:livetest .` from the repo root), then run `LIVETEST_IMAGE=localhost/butr/sitenexusmods:livetest` with `up` and with `test` (keep the variable set for both). The app container then runs that image as built: non-root, `--read-only`, `--cap-drop=ALL`, `no-new-privileges`, with a `/tmp` tmpfs, the live-test JSON mounted as `appsettings.<env>.json`, and the proxy CA trusted via `SSL_CERT_FILE`. `restart-app` re-creates the container so `set_app_env` overrides (passed as `--env-file`) apply.

Parsing service: by default the server downloads and parses mod files, and parses crash reports, in-process. Set `LIVETEST_PARSING=1` to also publish `src/BUTR.Site.NexusMods.Parsing.Service` and run it as `butr-livetest-parse` (a JIT build on `aspnet:10.0` as UID 1654), or `LIVETEST_PARSING_IMAGE=<image>` to run its production image, a Native AOT build (`podman build -f src/BUTR.Site.NexusMods.Parsing.Service/Dockerfile -t localhost/butr/sitenexusmods-parsing:livetest .`). Only the image catches AOT-only failures; check a service change with it. Either way the service runs `--read-only`, `--cap-drop=ALL`, `no-new-privileges`, with a `/tmp` tmpfs and memory/pids limits, gets no server config, and downloads through the same mitmproxy, whose CA is its only trust root (`SSL_CERT_FILE`). The server gets `Parsing__Endpoint=http://butr-livetest-parse:8080/` and the service in `NO_PROXY`. Keep the variable set for `up` and `test`, like `LIVETEST_IMAGE`: an image-mode `restart-app` re-creates the server container from it. The fakes and `calls.log` work the same in both modes, but parse and download log lines (crash reports included) are in the service's log (`livetest.sh parse-logs [N]`, `http://127.0.0.1:29080/health/live`), not in `app_log_*`.

Rebuild after changing server code: `up` (without `--no-build`) republishes and restarts the server container (and the parsing service, when enabled). Endpoints: API `http://127.0.0.1:29008`, Postgres `127.0.0.1:25432` (postgres/livetest), Mailpit UI `http://127.0.0.1:28025`. State lives in `.livetest/` (gitignored).

When done, run `down` unless the user wants to keep the stack.

## Writing checks

Suites are plain Python scripts in `tests/`, built on `tests/livetest.py`:

- `call(method, path, token=, apikey=, tenant=, body=, query=, headers=, raw=)` returns a `Response` with `.status`, `.value` (the `ApiResultModel` value) and `.refreshed_token`.
- `register("name")` creates a Nexus Mods user: any API key `key-<name>` is valid in the fake. `make_super_admin(user)` sets the flag and restarts the server so the token-state cache forgets the old version.
- `link_module(admin, user, "ModId", tenant)`, `create_api_key(user)`, `steam_assertion(...)`, `steam_link_return_to(user)`.
- `crash_report(...)` builds a v14 report. The fingerprint is the last exception type, its top five `at` frames and the involved modules, so equal values group together. `publish_reports([...])` puts reports in the fake crash reporter's listing; `run_job(admin, "CrashReportProcessorJob")` triggers a Quartz job and returns `(is_success, error)`. Global jobs need `group=0`.
- `psql(sql)`, `psql_rows(sql)`, `restart_app()`, `reset_stack()`.
- `mail_to(address)` polls Mailpit and returns the messages for an address with their `Text`/`HTML` bodies (the live-test config sends plain SMTP: `Email:Security` is `None`). Mailpit is not cleared by `reset_stack()`, so use a fresh address per check.
- `app_log_mark()` / `app_log_since(position)` read the server log written after a point, e.g. to assert that a request logged no `ERR` line. A restart starts a new log, so mark after it.
- `check(tag, name, ok, detail)` records a result; return `summary()` from `main()` for the exit code.

### Driving the fakes

Files under `.livetest/mocks/` (helpers: `write_mock`, `remove_mock`, `read_mock`, `mark`/`since`, `jsonl_since`):

| File | Effect |
| --- | --- |
| `crashreports/<tenant>/index.json`, `<file>.json` | crash-reporter listing and report content (`publish_reports` writes these) |
| `crashreports/<tenant>/<file>.fail`, `listing.fail` | that download, or the listing, answers 503 |
| `steam_mode` | `valid` (default), `invalid`, or `passthrough` to send `check_authentication` to real Steam. Like Steam, a `response_nonce` verifies once (spent ones in `steam/nonces.txt`), so build a fresh `steam_assertion` per call |
| `github/pulls_<repoId>.json`, `github/pulls_<repoId>.fail` | closed PRs returned to the daily GitHub reconcile, or 503 for that repository |
| `hooks_status` | status the webhook receiver answers (default 200) |
| `calls.log` | every outbound request the server made, plus notes (`BLOCKED` = unmocked host) |
| `webhooks.jsonl` | deliveries to `http://hooks.livetest.invalid/...` (use as a subscription URL) |
| `discord.jsonl` | Discord DMs and webhook posts (content and `allowed_mentions`) and linked-role pushes |
| `nexus/updated_<1w\|1m>.json`, `nexus/updated.fail` | v1 `updated.json` (default `[]`), or 503 |
| `nexus/mods/<modId>/files.json`, `nexus/modfiles/<id>/versions.json` | v3 mod files and versions; a mod with `files.json` is "published" in `mods/batch`; `versions.fail` answers 503 |
| `nexus/cdn/<path>` | object served with Range on `cdn.`, `cf-files.` and `mirror.livetest.invalid`; `repacked/<versionId>.zip` is what `download-repacked` links to. `<path>.status` fails body ranges, `<path>.norange` makes the mirror ignore Range, `<path>.delay` stalls every answer |
| `nexus/links/<fileId>.json`, `nexus/repacked/<versionId>.status` | v1 download links (default 403), forced `download-repacked` status |
| `nexus/ratelimit` | `none` strips the `X-RL-*` headers, `spent` reports both budgets spent |
| `steam/queryfiles.fail`, `steam/details/<id>.{json,fail,reset}` | workshop walk failure; item details (default empty), 503 or a dropped connection |
| `otel.jsonl` | written: OTLP/HTTP exports to `otel.livetest.invalid` (path, content type, size) |

`set_app_env({...})` restarts the server with extra environment variables (`Section__Key=value`, or `ASPNETCORE_ENVIRONMENT=Production`) written to `.livetest/app/livetest.env`; `set_app_env(None)` and `reset_stack()` remove them. The `host` suite uses it for OTLP, CORS and trusted proxies.

The `SteamDepot` account in the live-test config is a dummy: it enables workshop processing, but only run it with fake items that have no content manifest, or the depot client would try to log in to real Steam. The `modproviders` suite drives the Nexus Mods and Steam fakes above.

The `api` suite sends every GET in `src/BUTR.Site.NexusMods.Server.json` valid and malformed inputs and fails on any 5xx. The build rewrites that file, so a new endpoint is covered after the next `up`; give a new query parameter sample values in `SCALARS` there.

OAuth fakes: Discord accepts any code (`discord-<x>`), GitHub any code (user id 424242, repositories are `livetest/repo-<id>` with admin rights), Nexus Mods mod info says the caller owns the mod. To fake a new upstream, add a branch to `mocks/mocks.py` (it is copied into the state dir on `up`; mitmproxy reloads it on change, so during a session copy it to `.livetest/mocks/` too).

## Browser checks

`livetest.sh browser` starts a separate browser for the chrome-devtools MCP. Build the frontend against the stack and serve it on port 5173, which the dummy config uses for Steam and OAuth callbacks:

```bash
cd src/frontend && VITE_BACKEND_ENDPOINT=http://127.0.0.1:29008/ pnpm build && pnpm preview --port 5173 --strictPort --host localhost
```

Use `isolatedContext` pages, and sign in with "Use a Nexus Mods API key instead" and `key-<name>`. Running `test frontend` last leaves a seeded stack for this (accounts and data are listed at the top of `tests/frontend.py`). Search suggestions come from an index that `AutocompleteProcessorProcessorJob` fills; run it after ingesting reports. To sign a page in with a token minted over HTTP, set `localStorage.token` to `{"type":"Bearer","value":…}` in a navigation `initScript`. For a real Steam round trip, write `passthrough` to `steam_mode`, open the URL from `GET /api/v1/steam/open-id-link-url` (or `open-id-url`) in that browser, and ask the user to sign in to Steam there. `stop-browser` (or `down`) deletes the profile and the session it holds.

## Gotchas

- Use `127.0.0.1`, not `localhost`, from Python on Windows: `localhost` tries IPv6 first and costs about 2 s per request.
- Git Bash rewrites paths such as `/app` in arguments; the script disables that only for container-engine calls. Text with backslashes (regexes, escapes) gets mangled in heredocs: edit such files with the Edit/Write tools.
- The anonymous rate limit is 30 calls per minute per IP. A server restart (`reset`, `restart_app`) clears it.
- Token state (role, metadata version, signed-out tokens) is cached in memory for 10 minutes. After editing users in SQL, restart the server.
- The custom upsert (FlexLabs.Upsert) uses a column's default SQL only when the CLR value is null. A database-generated column on an upserted entity needs a nullable CLR type, or the upsert writes `0` or the epoch (see `QuartzExecutionLogEntity.LogId` and `DateAddedUtc`).
- Faked `api.nexusmods.com` responses carry the `X-RL-*` rate-limit headers: without them the client throws and drops a successful response.
- Jobs on cron schedules (per minute, hourly) also run during a test. They are harmless here, but expect extra rows in `quartz_log` and `calls.log`.
