"""Helpers shared by the live-test suites. Talks to the stack started by scripts/livetest.sh."""
import json
import os
import shutil
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid

# 127.0.0.1, not localhost: on Windows "localhost" tries IPv6 first and costs ~2 s per request.
BASE = os.environ.get("LIVETEST_BASE", f"http://127.0.0.1:{os.environ.get('LIVETEST_APP_PORT', '29008')}")
SKILL_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.dirname(os.path.dirname(os.path.dirname(SKILL_DIR)))
STATE = os.environ.get("LIVETEST_STATE", os.path.join(REPO, ".livetest"))
MOCKS = os.path.join(STATE, "mocks")
ENGINE = os.environ.get("LIVETEST_ENGINE") or ("podman" if shutil.which("podman") else "docker")
STEAM_REDIRECT = "http://localhost:5173/steam-openid-callback"

BANNERLORD, RIMWORLD = 1, 2

RESULTS = []


# ---------------------------------------------------------------- reporting

def check(tag, name, ok, detail=""):
    RESULTS.append((tag, name, bool(ok), detail))
    print(("PASS" if ok else "FAIL") + f"  [{tag}] {name}" + (f"  -- {str(detail)[:600]}" if detail and not ok else ""), flush=True)
    return bool(ok)


def summary():
    failed = [r for r in RESULTS if not r[2]]
    print(f"\n{len(RESULTS) - len(failed)}/{len(RESULTS)} passed", flush=True)
    return 1 if failed else 0


# ---------------------------------------------------------------- HTTP

class Response:
    def __init__(self, status, body, headers):
        self.status, self.body, self.headers = status, body, {k.lower(): v for k, v in headers.items()}

    @property
    def value(self):
        return self.body.get("value") if isinstance(self.body, dict) else None

    @property
    def refreshed_token(self):
        v = self.headers.get("authentication-refresh")
        return v[len("Bearer "):] if v else None

    def __repr__(self):
        return f"<{self.status} {str(self.body)[:300]}>"


def call(method, path, token=None, apikey=None, tenant=None, body=None, query=None, headers=None, raw=None):
    url = BASE + path + ("?" + urllib.parse.urlencode(query) if query else "")
    data = raw if raw is not None else (json.dumps(body).encode() if body is not None else None)
    req = urllib.request.Request(url, data=data, method=method)
    if data is not None:
        req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", "Bearer " + token)
    if apikey:
        req.add_header("X-Api-Key", apikey)
    if tenant is not None:
        req.add_header("Tenant", str(tenant))
    for k, v in (headers or {}).items():
        req.add_header(k, v)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            raw_body = r.read()
            status, hdrs = r.status, dict(r.headers)
    except urllib.error.HTTPError as e:
        raw_body, status, hdrs = e.read(), e.code, dict(e.headers)
    try:
        parsed = json.loads(raw_body) if raw_body else None
    except ValueError:
        parsed = raw_body.decode(errors="replace")
    return Response(status, parsed, hdrs)


def wait_up(timeout=180):
    end = time.time() + timeout
    while time.time() < end:
        try:
            if call("GET", "/api/v1/steam/open-id-url").status == 200:
                return
        except Exception:
            pass
        time.sleep(2)
    sys.exit("server is not answering; run scripts/livetest.sh up")


# ---------------------------------------------------------------- containers and database

def engine(*args, check_=True):
    return subprocess.run([ENGINE, *args], capture_output=True, text=True, check=check_)


def psql(sql):
    r = engine("exec", "butr-livetest-pg", "psql", "-U", "postgres", "-d", "site", "-v", "ON_ERROR_STOP=1", "-tAc", sql, check_=False)
    if r.returncode != 0:
        raise RuntimeError(f"psql failed: {r.stderr.strip()} -- {sql}")
    return r.stdout.strip()


def psql_rows(sql):
    out = psql(sql)
    return [line.split("|") for line in out.splitlines() if line]


def _app_log_streams():
    r = engine("logs", "butr-livetest-app", check_=False)
    return r.stdout.splitlines(), r.stderr.splitlines()


def app_log_mark():
    """Position in the server log; pass it to app_log_since(). Each stream is counted on its own: lines are not
    interleaved across them, so one combined count would hide stdout lines written after the mark."""
    out, err = _app_log_streams()
    return len(out), len(err)


def app_log_lines():
    out, err = _app_log_streams()
    return out + err


def app_log_since(position):
    """Server log lines written after app_log_mark(). A restart in between starts a new log, so mark after it."""
    out, err = _app_log_streams()
    return out[position[0]:] + err[position[1]:]


MAIL_BASE = f"http://127.0.0.1:{os.environ.get('LIVETEST_MAIL_PORT', '28025')}"


def mail_to(address, timeout=60):
    """Mailpit messages for an address (newest first), with their text bodies. Polls until one arrives."""
    end = time.time() + timeout
    while True:
        query = urllib.parse.urlencode({"query": f"to:{address}"})
        with urllib.request.urlopen(f"{MAIL_BASE}/api/v1/search?{query}", timeout=30) as r:
            summaries = json.loads(r.read()).get("messages") or []
        if summaries or time.time() >= end:
            break
        time.sleep(1)
    messages = []
    for s in summaries:
        with urllib.request.urlopen(f"{MAIL_BASE}/api/v1/message/{s['ID']}", timeout=30) as r:
            messages.append(json.loads(r.read()))
    return messages


def reset_stack():
    """Empty, freshly migrated database and cleared mock state; same as `livetest.sh reset`."""
    engine("exec", "butr-livetest-pg", "psql", "-U", "postgres", "-d", "postgres", "-qc", "DROP DATABASE IF EXISTS site WITH (FORCE);", "-c", "CREATE DATABASE site;")
    for name in ("crashreports", "github", "nexus", "steam"):
        shutil.rmtree(mock_path(name), ignore_errors=True)
        os.makedirs(mock_path(name), exist_ok=True)
    for name in ("calls.log", "webhooks.jsonl", "discord.jsonl", "otel.jsonl", "steam_mode", "hooks_status"):
        remove_mock(name)
    if os.path.exists(os.path.join(STATE, "app", "livetest.env")):
        os.remove(os.path.join(STATE, "app", "livetest.env"))
    restart_app()


def restart_app():
    # Through the script: with LIVETEST_IMAGE set the container is re-created so set_app_env overrides apply.
    # Not plain "bash": on Windows that can resolve to WSL's System32\bash.exe instead of Git Bash.
    shell = os.environ.get("LIVETEST_BASH") or shutil.which("bash")
    subprocess.run([shell, os.path.join(SKILL_DIR, "scripts", "livetest.sh"), "restart-app"], check=True, stdout=subprocess.DEVNULL)
    wait_up()


def set_app_env(values=None):
    """Restarts the server with extra environment variables (e.g. {"Oltp__TracesEndpoint": "..."}, or
    {"ASPNETCORE_ENVIRONMENT": "Production"}); None restores the default. Kept until the next publish or set_app_env()."""
    path = os.path.join(STATE, "app", "livetest.env")
    if values:
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write("".join(f"{k}={v}\n" for k, v in values.items()))
    elif os.path.exists(path):
        os.remove(path)
    restart_app()


# ---------------------------------------------------------------- mock state

def mock_path(*parts):
    return os.path.join(MOCKS, *parts)


def write_mock(rel, content):
    path = mock_path(*rel.split("/"))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(content if isinstance(content, str) else json.dumps(content))


def remove_mock(rel):
    try:
        os.remove(mock_path(*rel.split("/")))
    except FileNotFoundError:
        pass


def read_mock(rel, default=""):
    try:
        with open(mock_path(*rel.split("/")), encoding="utf-8") as f:
            return f.read()
    except FileNotFoundError:
        return default


def mark(rel="calls.log"):
    return len(read_mock(rel))


def since(position, rel="calls.log"):
    return read_mock(rel)[position:]


def jsonl_since(position, rel):
    return [json.loads(line) for line in since(position, rel).splitlines() if line.strip()]


# ---------------------------------------------------------------- users

class User:
    def __init__(self, name, token, profile):
        self.name, self.token, self.profile = name, token, profile
        self.id = profile["userId"]
        self.key = f"key-{name}"
        self.api_key = None

    def refresh(self):
        r = call("POST", "/api/v1/nexus-mods/authenticate-via-api-key", body={"apiKey": self.key})
        assert r.status == 200, r
        self.token = r.value["token"]
        return self


def register(name, email=True):
    """Registers (or signs in) a Nexus Mods user through the faked validate endpoint."""
    r = call("POST", "/api/v1/nexus-mods/register-via-api-key", body={"apiKey": f"key-{name}", "email": f"{name}@livetest.invalid" if email else None})
    if r.status != 200:
        r = call("POST", "/api/v1/nexus-mods/authenticate-via-api-key", body={"apiKey": f"key-{name}"})
    assert r.status == 200, r
    return User(name, r.value["token"], r.value["profile"])


def make_super_admin(user):
    psql(f"UPDATE \"user\".\"user\" SET is_super_admin = true, metadata_version = metadata_version + 1 WHERE id = '{user.id}'")
    # The token-state cache keeps the old version for up to 10 minutes; a fresh process forgets it.
    restart_app()
    return user.refresh()


def create_api_key(user):
    r = call("POST", "/api/v1/user/api-keys", token=user.token, body={"name": "livetest"})
    assert r.status == 200, r
    user.api_key = r.value["key"]
    return user.api_key


def link_module(admin, user, module_id, tenant=BANNERLORD):
    r = call("POST", "/api/v1/nexus-mods-user-to-module", token=admin.token, tenant=tenant,
             query={"user-integration-type": "NexusMods", "user-id": str(nexus_user_id(user.name)), "module-id": module_id})
    assert r.status == 200, r
    return r


def nexus_user_id(name):
    import zlib
    return 1000 + zlib.crc32(name.encode()) % 900000


# ---------------------------------------------------------------- jobs

def run_job(admin, job, tenant=BANNERLORD, timeout=120, group=None):
    """Triggers a Quartz job through the API and waits for its quartz_log row. Returns (is_success, error_message).
    Global jobs live in group 0 and are triggered from any tenant by a super administrator: pass group=0."""
    # fire_time_utc: set by Quartz for the run itself, so it also identifies runs that started before this call.
    before = psql("SELECT now() - interval '1 second'")
    r = call("POST", "/api/v1/quartz/Triggers", token=admin.token, tenant=tenant, query={"job-id": job})
    assert r.status == 200, (job, r)
    end = time.time() + timeout
    while time.time() < end:
        rows = psql_rows(
            "SELECT is_success, coalesce(error_message, '') FROM quartz.quartz_log "
            f"WHERE job_name = '{job}' AND job_group = '{tenant if group is None else group}' AND fire_time_utc > '{before}' AND is_success IS NOT NULL AND job_run_time IS NOT NULL "
            "ORDER BY fire_time_utc DESC LIMIT 1")
        if rows:
            return rows[0][0] == "t", rows[0][1]
        time.sleep(1)
    return None, "timed out waiting for the quartz_log row"


# ---------------------------------------------------------------- Steam

def steam_assertion(steam_id, return_to=STEAM_REDIRECT, **override):
    claimed = f"https://steamcommunity.com/openid/id/{steam_id}"
    a = {
        "openid.ns": "http://specs.openid.net/auth/2.0", "openid.mode": "id_res",
        "openid.op_endpoint": "https://steamcommunity.com/openid/login",
        "openid.claimed_id": claimed, "openid.identity": claimed, "openid.return_to": return_to,
        "openid.response_nonce": time.strftime("%Y-%m-%dT%H:%M:%SZ") + uuid.uuid4().hex[:6],
        "openid.assoc_handle": "1234567890",
        "openid.signed": "signed,op_endpoint,claimed_id,identity,return_to,response_nonce,assoc_handle",
        "openid.sig": "c2ln",
    }
    a.update(override)
    return a


def steam_link_return_to(user):
    r = call("GET", "/api/v1/steam/open-id-link-url", token=user.token)
    return urllib.parse.parse_qs(urllib.parse.urlparse(r.value["url"]).query)["openid.return_to"][0]


# ---------------------------------------------------------------- crash reports

def crash_report(*, exception_type="System.NullReferenceException", message="Object reference not set",
                 frames=("at Mod.A.Do()", "at Mod.B.Run()"), modules=(("ModA", "v1.0.0", None),),
                 involved=("ModA",), game_version="e1.2.3.0", report_id=None):
    """A minimal v14 crash report. Same exception type, frames and involved modules give the same fingerprint."""
    return {
        "id": report_id or str(uuid.uuid4()),
        "version": 14,
        "exception": {
            "sourceAssemblyId": None, "sourceModuleId": involved[0] if involved else None, "sourceLoaderPluginId": None,
            "type": exception_type, "message": message, "callStack": "\n".join(frames),
            "innerException": None, "additionalMetadata": [],
        },
        "metadata": {
            "gameName": "Mount & Blade II: Bannerlord", "gameVersion": game_version,
            "loaderPluginProviderName": None, "loaderPluginProviderVersion": None, "launcherType": None, "launcherVersion": None,
            "runtime": None, "operatingSystemType": "Windows", "operatingSystemVersion": "10", "additionalMetadata": [],
        },
        "modules": [{
            "id": mid, "name": mid, "version": ver, "isExternal": False, "isOfficial": False, "isSingleplayer": True,
            "isMultiplayer": False, "url": url, "updateInfo": None, "dependencyMetadatas": [], "subModules": [],
            "capabilities": [], "additionalMetadata": [],
        } for mid, ver, url in modules],
        "involvedModules": [{"moduleOrLoaderPluginId": m, "enhancedStacktraceFrameName": f"{m}.Frame", "additionalMetadata": []} for m in involved],
        "enhancedStacktrace": [], "assemblies": [], "nativeModules": [], "harmonyPatches": [], "loaderPlugins": [],
        "involvedLoaderPlugins": [], "additionalMetadata": [],
    }


def publish_reports(reports, tenant=BANNERLORD, raw=None):
    """Adds reports to the fake crash reporter's listing. Returns the file ids. `raw` maps file id -> content override."""
    index_rel = f"crashreports/{tenant}/index.json"
    index = json.loads(read_mock(index_rel, "[]"))
    files = []
    for report in reports:
        file_id = uuid.uuid4().hex[:16].upper()
        write_mock(f"crashreports/{tenant}/{file_id}.json", (raw or {}).get(report["id"]) or json.dumps(report))
        index.append({"file": file_id, "id": report["id"], "version": 14, "date": time.strftime("%Y-%m-%dT%H:%M:%S+00:00", time.gmtime())})
        files.append(file_id)
    write_mock(index_rel, index)
    return files
