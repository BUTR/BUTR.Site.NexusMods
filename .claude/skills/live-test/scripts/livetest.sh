#!/usr/bin/env bash
# Local live-test stack: the published server on a throwaway Postgres, behind a mitmproxy that fakes every third party.
# Usage: livetest.sh up [--no-build] | test [suite...] | down | reset | restart-app | status | logs [N] | parse-logs [N] | psql [SQL] | browser | stop-browser
# LIVETEST_IMAGE=<image> runs that production image (read-only root FS) instead of publishing the server into aspnet.
# LIVETEST_PARSING=1 adds the parsing service (published) and points the server at it; LIVETEST_PARSING_IMAGE=<image>
# runs that service image instead. Neither set: the server parses mod files in-process.
set -euo pipefail

SKILL_DIR="$(cd "$(dirname "$0")/.." && pwd)"
REPO="$(cd "$SKILL_DIR/../../.." && pwd)"
STATE="${LIVETEST_STATE:-$REPO/.livetest}"
ENGINE="${LIVETEST_ENGINE:-$(command -v podman >/dev/null 2>&1 && echo podman || echo docker)}"
NET=butr-livetest
PG=butr-livetest-pg MAIL=butr-livetest-mail MITM=butr-livetest-mitm APP=butr-livetest-app PARSE=butr-livetest-parse
APP_PORT="${LIVETEST_APP_PORT:-29008}" PG_PORT="${LIVETEST_PG_PORT:-25432}" MAIL_PORT="${LIVETEST_MAIL_PORT:-28025}"
PARSE_PORT="${LIVETEST_PARSE_PORT:-29080}"
ENVIRONMENT="${LIVETEST_ENVIRONMENT:-Development}"   # Development turns on the permissive CORS policy browsers need
IMAGE="${LIVETEST_IMAGE:-}"
PARSE_IMAGE="${LIVETEST_PARSING_IMAGE:-}"
PARSE_ON=0
[[ -n "$PARSE_IMAGE" || "${LIVETEST_PARSING:-0}" == 1 ]] && PARSE_ON=1
# Writable paths the production image needs on a read-only root FS (see docs/deployment.md).
IMAGE_TMPFS="${LIVETEST_IMAGE_TMPFS:-/tmp:rw,noexec,nosuid,nodev,size=64m}"
NO_PROXY_HOSTS="$PG,$MAIL,localhost,127.0.0.1"
APP_PARSE_ENV=()
if [[ $PARSE_ON == 1 ]]; then
  NO_PROXY_HOSTS="$NO_PROXY_HOSTS,$PARSE"
  APP_PARSE_ENV=(-e "Parsing__Endpoint=http://$PARSE:8080/")
fi

# Host path in the form the container engine accepts (Windows drive paths under Git Bash).
hostpath() { if command -v cygpath >/dev/null 2>&1; then cygpath -m "$1"; else echo "$1"; fi; }
# Git Bash would rewrite container-side paths such as /app; only engine calls opt out of that.
eng() { MSYS_NO_PATHCONV=1 "$ENGINE" "$@"; }

wait_http() {
  for _ in $(seq 1 90); do
    curl -fsS -o /dev/null "http://127.0.0.1:$APP_PORT/api/v1/steam/open-id-url" 2>/dev/null && return 0
    sleep 2
  done
  echo "server did not answer on :$APP_PORT; last log lines:" >&2
  eng logs --tail 40 "$APP" >&2 || true
  return 1
}

publish() {
  echo "publishing server -> $STATE/app"
  rm -rf "$STATE/app"
  dotnet publish "$(hostpath "$REPO/src/BUTR.Site.NexusMods.Server/BUTR.Site.NexusMods.Server.csproj")" -c Release -o "$(hostpath "$STATE/app")" -nologo -v q
  # Never let the developer's real config (remote database, real secrets) into the test container.
  rm -f "$STATE/app/appsettings.Development.json" "$STATE/app/appsettings.Development.example.json"
}

publish_parse() {
  echo "publishing parsing service -> $STATE/parse"
  rm -rf "$STATE/parse"
  dotnet publish "$(hostpath "$REPO/src/BUTR.Site.NexusMods.Parsing.Service/BUTR.Site.NexusMods.Parsing.Service.csproj")" -c Release -o "$(hostpath "$STATE/parse")" -nologo -v q
  rm -f "$STATE/parse/appsettings.Development.json"
}

# The parsing service, hardened as in docs/deployment.md either way: no server config or secrets, downloads only
# through the fake proxy, whose CA is its only trust root.
start_parse() {
  eng rm -f "$PARSE" >/dev/null 2>&1 || true
  [[ $PARSE_ON == 1 ]] || return 0
  local run=(run -d --name "$PARSE" --network "$NET" -p "$PARSE_PORT:8080" --read-only --cap-drop=ALL --security-opt no-new-privileges
    --tmpfs "/tmp:rw,noexec,nosuid,nodev,size=64m" --memory 1g --pids-limit 256
    -v "$(hostpath "$STATE/mitm/mitmproxy-ca-cert.pem"):/livetest/ca.pem:ro" -e SSL_CERT_FILE=/livetest/ca.pem
    -e HTTP_PROXY="http://$MITM:8080" -e HTTPS_PROXY="http://$MITM:8080")
  if [[ -n "$PARSE_IMAGE" ]]; then
    eng "${run[@]}" "$PARSE_IMAGE" >/dev/null
  else
    eng "${run[@]}" --user 1654 -v "$(hostpath "$STATE/parse"):/app:ro" -w /app \
      mcr.microsoft.com/dotnet/aspnet:10.0 dotnet BUTR.Site.NexusMods.Parsing.Service.dll >/dev/null
  fi
  for _ in $(seq 1 30); do
    curl -fsS -o /dev/null "http://127.0.0.1:$PARSE_PORT/health/live" 2>/dev/null && return 0
    sleep 1
  done
  echo "parsing service did not answer on :$PARSE_PORT; last log lines:" >&2
  eng logs --tail 40 "$PARSE" >&2 || true
  return 1
}

start_app() {
  eng rm -f "$APP" >/dev/null 2>&1 || true
  if [[ -n "$IMAGE" ]]; then start_image; return; fi
  eng run -d --name "$APP" --network "$NET" --user root -p "$APP_PORT:9008" \
    -v "$(hostpath "$STATE/app"):/app" -v "$(hostpath "$SKILL_DIR/config"):/cfg:ro" -v "$(hostpath "$STATE/mitm"):/mitm:ro" \
    -e ASPNETCORE_ENVIRONMENT="$ENVIRONMENT" "${APP_PARSE_ENV[@]}" \
    -e HTTP_PROXY="http://$MITM:8080" -e HTTPS_PROXY="http://$MITM:8080" -e NO_PROXY="$NO_PROXY_HOSTS" \
    mcr.microsoft.com/dotnet/aspnet:10.0 sh /cfg/start.sh >/dev/null
}

# The production image as built: its own user, read-only root FS, config and the proxy CA mounted read-only, and
# set_app_env overrides passed as an env file (the image has no shell to source one).
start_image() {
  local env="ASPNETCORE_ENVIRONMENT=$ENVIRONMENT" args=() t
  if [[ -f "$STATE/app/livetest.env" ]]; then
    args+=(--env-file "$(hostpath "$STATE/app/livetest.env")")
    t="$(grep -E '^ASPNETCORE_ENVIRONMENT=' "$STATE/app/livetest.env" | tail -1 || true)"
    [[ -n "$t" ]] && env="$t"
  fi
  for t in $IMAGE_TMPFS; do args+=(--tmpfs "$t"); done
  eng run -d --name "$APP" --network "$NET" -p "$APP_PORT:9008" --read-only --cap-drop=ALL --security-opt no-new-privileges "${args[@]}" \
    -v "$(hostpath "$SKILL_DIR/config/appsettings.LiveTest.json"):/app/appsettings.${env#ASPNETCORE_ENVIRONMENT=}.json:ro" \
    -v "$(hostpath "$STATE/mitm/mitmproxy-ca-cert.pem"):/livetest/ca.pem:ro" -e SSL_CERT_FILE=/livetest/ca.pem \
    -e "$env" "${APP_PARSE_ENV[@]}" \
    -e HTTP_PROXY="http://$MITM:8080" -e HTTPS_PROXY="http://$MITM:8080" -e NO_PROXY="$NO_PROXY_HOSTS" \
    "$IMAGE" >/dev/null
}

# Applies set_app_env changes: a restart re-reads /app/livetest.env when published; the image needs a new container.
cmd_restart_app() {
  if [[ -n "$IMAGE" ]]; then start_app; else eng restart "$APP" >/dev/null; fi
  wait_http
}

# Starts the named container if it exists, otherwise creates it on the stack network with the given arguments.
ensure() {
  local name="$1"; shift
  if eng container inspect "$name" >/dev/null 2>&1; then eng start "$name" >/dev/null
  else eng run -d --name "$name" --network "$NET" "$@" >/dev/null; fi
}

cmd_up() {
  local build=1
  [[ "${1:-}" == "--no-build" ]] && build=0
  mkdir -p "$STATE/mitm" "$STATE/mocks/crashreports" "$STATE/mocks/github"
  cp "$SKILL_DIR/mocks/mocks.py" "$STATE/mocks/mocks.py"
  if [[ -z "$IMAGE" ]] && [[ $build == 1 || ! -f "$STATE/app/BUTR.Site.NexusMods.Server.dll" ]]; then publish; fi
  if [[ $PARSE_ON == 1 && -z "$PARSE_IMAGE" ]] && [[ $build == 1 || ! -f "$STATE/parse/BUTR.Site.NexusMods.Parsing.Service.dll" ]]; then publish_parse; fi
  mkdir -p "$STATE/app"

  eng network inspect "$NET" >/dev/null 2>&1 || eng network create "$NET" >/dev/null
  ensure "$PG" -e POSTGRES_PASSWORD=livetest -e POSTGRES_DB=site -p "$PG_PORT:5432" docker.io/library/postgres:17-alpine
  ensure "$MAIL" -p "$MAIL_PORT:8025" docker.io/axllent/mailpit:latest
  ensure "$MITM" -v "$(hostpath "$STATE/mocks"):/livetest" -v "$(hostpath "$STATE/mitm"):/home/mitmproxy/.mitmproxy"     docker.io/mitmproxy/mitmproxy:latest mitmdump -q -s /livetest/mocks.py --set block_global=false --set connection_strategy=lazy
  for _ in $(seq 1 30); do [[ -f "$STATE/mitm/mitmproxy-ca-cert.pem" ]] && break; sleep 1; done
  for _ in $(seq 1 30); do eng exec "$PG" pg_isready -U postgres >/dev/null 2>&1 && break; sleep 1; done
  start_parse
  start_app
  wait_http
  echo "up: api http://127.0.0.1:$APP_PORT  postgres 127.0.0.1:$PG_PORT (postgres/livetest)  mailpit http://127.0.0.1:$MAIL_PORT  state $STATE"
  if [[ $PARSE_ON == 1 ]]; then echo "    parsing service http://127.0.0.1:$PARSE_PORT (server uses it)"; else echo "    parsing: in-process"; fi
}

cmd_reset() {
  eng exec "$PG" psql -U postgres -d postgres -qc "DROP DATABASE IF EXISTS site WITH (FORCE);" -c "CREATE DATABASE site;"
  rm -rf "$STATE/mocks/crashreports" "$STATE/mocks/github"
  rm -f "$STATE/mocks/"{calls.log,webhooks.jsonl,discord.jsonl,steam_mode,hooks_status}
  mkdir -p "$STATE/mocks/crashreports" "$STATE/mocks/github"
  rm -f "$STATE/app/livetest.env"
  cmd_restart_app
  echo "reset: empty database migrated, mock state cleared"
}

cmd_down() {
  cmd_stop_browser || true
  eng rm -f "$APP" "$PARSE" "$MITM" "$MAIL" "$PG" >/dev/null 2>&1 || true
  eng network rm "$NET" >/dev/null 2>&1 || true
  rm -rf "$STATE"
  echo "down: containers, network and $STATE removed"
}

cmd_status() { eng ps -a --filter "name=butr-livetest" --format '{{.Names}}\t{{.Status}}\t{{.Ports}}'; }
cmd_logs() { eng logs --tail "${1:-80}" "$APP" 2>&1; }
cmd_parse_logs() { eng logs --tail "${1:-80}" "$PARSE" 2>&1; }
cmd_psql() { if [[ $# -gt 0 ]]; then eng exec "$PG" psql -U postgres -d site -tAc "$*"; else eng exec -it "$PG" psql -U postgres -d site; fi; }

# A separate Chromium-family browser with remote debugging on :9222 for the chrome-devtools MCP, on a throwaway profile.
cmd_browser() {
  local profile="$STATE/browser-profile" exe=""
  for c in "/c/Program Files/Google/Chrome/Application/chrome.exe" "/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe" \
           "$(command -v google-chrome || true)" "$(command -v chromium || true)" "$(command -v microsoft-edge || true)"; do
    [[ -n "$c" && -x "$c" ]] && { exe="$c"; break; }
  done
  [[ -z "$exe" ]] && { echo "no Chrome or Edge found" >&2; return 1; }
  mkdir -p "$profile"
  "$exe" --remote-debugging-port=9222 --user-data-dir="$(hostpath "$profile")" --no-first-run --no-default-browser-check about:blank >/dev/null 2>&1 &
  sleep 3
  curl -fsS http://127.0.0.1:9222/json/version >/dev/null && echo "browser: devtools on :9222, profile $profile"
}

cmd_stop_browser() {
  local profile; profile="$(hostpath "$STATE/browser-profile")"
  if command -v powershell.exe >/dev/null 2>&1; then
    powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process | Where-Object { \$_.CommandLine -like '*$profile*' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force -ErrorAction SilentlyContinue }" >/dev/null 2>&1 || true
  else
    pkill -f -- "--user-data-dir=$profile" 2>/dev/null || true
  fi
  sleep 1
  rm -rf "$STATE/browser-profile"
}

# Runs the given suites (file names in tests/ without .py), or all of them. Each suite resets the stack first.
cmd_test() {
  local suites=("$@") failed=0 py
  # The first interpreter that really is Python 3.9+ (on Windows "python3" may be the Microsoft Store stub).
  for py in python3 python py; do
    command -v "$py" >/dev/null 2>&1 && "$py" -c 'import sys; sys.exit(sys.version_info < (3, 9))' >/dev/null 2>&1 && break
    py=""
  done
  [[ -z "$py" ]] && { echo "Python 3.9+ not found" >&2; return 1; }
  if [[ ${#suites[@]} -eq 0 ]]; then
    for f in "$SKILL_DIR"/tests/*.py; do [[ "$(basename "$f")" == livetest.py ]] || suites+=("$(basename "$f" .py)"); done
  fi
  for suite in "${suites[@]}"; do
    echo "== $suite"
    (cd "$SKILL_DIR/tests" && LIVETEST_BASH="$BASH" "$py" "$suite.py") || failed=1
  done
  return $failed
}

case "${1:-}" in
  up) shift; cmd_up "$@" ;;
  test) shift; cmd_test "$@" ;;
  down) cmd_down ;;
  reset) cmd_reset ;;
  restart-app) cmd_restart_app ;;
  status) cmd_status ;;
  logs) shift; cmd_logs "$@" ;;
  parse-logs) shift; cmd_parse_logs "$@" ;;
  psql) shift; cmd_psql "$@" ;;
  browser) cmd_browser ;;
  stop-browser) cmd_stop_browser ;;
  *) echo "usage: $0 up [--no-build] | test [suite...] | down | reset | restart-app | status | logs [N] | parse-logs [N] | psql [SQL] | browser | stop-browser" >&2; exit 2 ;;
esac
