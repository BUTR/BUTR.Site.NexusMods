"""mitmproxy addon for the live-test stack.

Every outbound HTTP(S) call of the server goes through this proxy. Known third parties are faked from files under
/livetest (the stack's state/mocks directory, shared with the host); every other host gets a 503 so a test can never
reach a real service by accident. Each request is appended to /livetest/calls.log.

Files the tests write to drive the fakes (all optional):
  steam_mode                      valid (default) | invalid | passthrough (forward check_authentication to real Steam);
                                  a response_nonce verifies once, like Steam (spent ones: steam/nonces.txt)
  crashreports/<tenant>/index.json   list of {"file","id","version","date"} served by getnewcrashreports/getmetadata
  crashreports/<tenant>/<file>.json  report content; <file>.fail makes that download answer 503
  crashreports/<tenant>/listing.fail makes the listing endpoints answer 503
  github/pulls_<repoId>.json      closed pull requests returned for that repository
  github/pulls_<repoId>.fail      that repository's pull request listing answers 503
  hooks_status                    HTTP status the webhook receiver answers (default 200)
  nexus/updated_<1d|1w|1m>.json   v1 updated.json for that period (default []); nexus/updated.fail answers 503
  nexus/ratelimit                 "none" strips the X-RL-* headers; "spent" reports daily and hourly budgets spent, reset passed
  nexus/mods/<modId>/files.json   v3 mod files ({"data":{"mod_files":[...]}}); a mod with this file is "published" in mods/batch
  nexus/modfiles/<id>/versions.json  v3 versions of a mod file; versions.fail answers 503
  nexus/repacked/<versionId>.status  status for download-repacked; otherwise a link to cdn/repacked/<versionId>.zip, or 404
  nexus/links/<fileId>.json       v1 download_link.json (list of {"URI": ...}); default 403 (non-premium key)
  nexus/cdn/<path>                object served with Range support on cdn.livetest.invalid, cf-files.livetest.invalid and
                                  mirror.livetest.invalid; <path>.status answers that status to every non-suffix range,
                                  <path>.norange makes mirror.livetest.invalid answer 200 with the whole object,
                                  <path>.delay waits that many seconds before every answer,
                                  <path>.failrange ("lo-hi") answers 503 to ranges starting inside that byte window
  otel.jsonl                      (written) OTLP/HTTP exports to otel.livetest.invalid: path, content type, body size
  steam/queryfiles.json           IPublishedFileService/QueryFiles response (default: no items); queryfiles.fail answers 503
  steam/details/<id>.json         GetPublishedFileDetails response (default: empty publishedfiledetails); <id>.fail answers 503,
                                  <id>.reset drops the connection

Files the fakes write for the tests to read:
  calls.log, webhooks.jsonl (deliveries to hooks.livetest.invalid), discord.jsonl (DMs, webhooks, role-connection pushes)
"""
import asyncio
import json
import os
import re
import time
import zlib
from urllib.parse import parse_qs, urlparse

from mitmproxy import http

ROOT = "/livetest"


def _path(*parts):
    return os.path.join(ROOT, *parts)


def _read(*parts, default=None):
    try:
        with open(_path(*parts), encoding="utf-8") as f:
            return f.read()
    except FileNotFoundError:
        return default


def _append(name, line):
    with open(_path(name), "a", encoding="utf-8") as f:
        f.write(line + "\n")


def _json(flow, status, body):
    flow.response = http.Response.make(status, json.dumps(body), {"Content-Type": "application/json"})


def _text(flow, status, body, content_type="text/plain"):
    flow.response = http.Response.make(status, body, {"Content-Type": content_type})


def nexus_user(key):
    """Any key of the form key-<name> is valid; the user id is stable per name."""
    if not key.startswith("key-") or len(key) < 5:
        return None
    name = key[4:]
    return 1000 + zlib.crc32(name.encode()) % 900000, name


def crash_reporter(flow, path):
    parts = path.strip("/").split("/")
    tenant = parts[0]
    rest = "/".join(parts[1:])
    base = ("crashreports", tenant)
    index = json.loads(_read(*base, "index.json", default="[]"))

    if rest in ("getnewcrashreports", "getmetadata", "getallfilenames"):
        if os.path.exists(_path(*base, "listing.fail")):
            _text(flow, 503, "listing down")
            return
        if rest == "getallfilenames":
            _json(flow, 200, [x["file"] for x in index])
        elif rest == "getmetadata":
            wanted = set(json.loads(flow.request.get_text() or "[]"))
            _json(flow, 200, [x for x in index if x["file"] in wanted])
        else:
            _json(flow, 200, index)
        return

    file = rest.rsplit(".", 1)[0]
    if os.path.exists(_path(*base, file + ".fail")):
        _text(flow, 503, "file down")
        return
    content = _read(*base, rest)
    if content is None:
        _text(flow, 404, "not found")
        return
    _text(flow, 200, content, "application/json" if rest.endswith(".json") else "text/html")


# Real Nexus Mods responses always carry these; the client throws (and drops the response) without them.
NEXUS_RATE_LIMIT_HEADERS = {
    "X-RL-Daily-Limit": "20000", "X-RL-Daily-Remaining": "19999", "X-RL-Daily-Reset": "2099-01-01T00:00:00+00:00",
    "X-RL-Hourly-Limit": "500", "X-RL-Hourly-Remaining": "499", "X-RL-Hourly-Reset": "2099-01-01T00:00:00+00:00",
}


NEXUS_SPENT_RATE_LIMIT_HEADERS = {
    "X-RL-Daily-Limit": "20000", "X-RL-Daily-Remaining": "0", "X-RL-Daily-Reset": "2000-01-01T00:00:00+00:00",
    "X-RL-Hourly-Limit": "0", "X-RL-Hourly-Remaining": "0", "X-RL-Hourly-Reset": "2000-01-01T00:00:00+00:00",
}

CDN_HOSTS = ("cdn.livetest.invalid", "cf-files.livetest.invalid", "mirror.livetest.invalid")


def response(flow: http.HTTPFlow) -> None:
    if flow.request.pretty_host == "api.nexusmods.com" and flow.response is not None:
        mode = (_read("nexus", "ratelimit", default="") or "").strip()
        if mode == "none":
            for k in NEXUS_RATE_LIMIT_HEADERS:
                flow.response.headers.pop(k, None)
            return
        for k, v in (NEXUS_SPENT_RATE_LIMIT_HEADERS if mode == "spent" else NEXUS_RATE_LIMIT_HEADERS).items():
            flow.response.headers.setdefault(k, v)


def _read_bytes(*parts):
    try:
        with open(_path(*parts), "rb") as f:
            return f.read()
    except FileNotFoundError:
        return None


def nexus_cdn(flow, host, path):
    rel = path.split("?")[0].lstrip("/")
    data = _read_bytes("nexus", "cdn", rel)
    if data is None:
        _text(flow, 404, "no such object")
        return
    rng = flow.request.headers.get("Range", "")
    if host == "mirror.livetest.invalid" and os.path.exists(_path("nexus", "cdn", rel + ".norange")):
        flow.response = http.Response.make(200, data, {"Content-Type": "application/octet-stream"})
        return
    if flow.request.method == "HEAD":
        _text(flow, 405, "")
        return
    m = re.fullmatch(r"bytes=(\d*)-(\d*)", rng)
    if not m:
        flow.response = http.Response.make(200, data, {"Content-Type": "application/octet-stream"})
        return
    start, end = m.group(1), m.group(2)
    if start == "":
        lo, hi = max(0, len(data) - int(end)), len(data) - 1
    else:
        status = _read("nexus", "cdn", rel + ".status")
        if status:
            _text(flow, int(status.strip()), "injected failure")
            return
        window = _read("nexus", "cdn", rel + ".failrange")
        if window:
            fail_lo, fail_hi = (int(x) for x in window.strip().split("-"))
            if fail_lo <= int(start) <= fail_hi:
                _append("calls.log", f"  failrange 503 for {rng}")
                _text(flow, 503, "injected failure")
                return
        lo, hi = int(start), min(int(end) if end else len(data) - 1, len(data) - 1)
    flow.response = http.Response.make(206, data[lo:hi + 1], {
        "Content-Type": "application/octet-stream", "Content-Range": f"bytes {lo}-{hi}/{len(data)}"})


def nexus_api(flow, path, method):
    """v1 updated.json / download_link.json and the v3 endpoints mod processing uses. Returns True when answered."""
    bare = path.split("?")[0]
    query = parse_qs(urlparse(path).query)
    if bare.endswith("/mods/updated.json"):
        if os.path.exists(_path("nexus", "updated.fail")):
            _text(flow, 503, "injected failure")
        else:
            period = query.get("period", ["1w"])[0]
            flow.response = http.Response.make(200, _read("nexus", f"updated_{period}.json", default="[]"), {"Content-Type": "application/json"})
        return True
    m = re.fullmatch(r"/v1/games/[^/]+/mods/\d+/files/(\d+)/download_link\.json", bare)
    if m:
        links = _read("nexus", "links", f"{m.group(1)}.json")
        if links is None:
            _json(flow, 403, {"message": "premium only"})
        else:
            flow.response = http.Response.make(200, links, {"Content-Type": "application/json"})
        return True
    if bare == "/v3/mods/batch" and method == "POST":
        uids = json.loads(flow.request.get_text() or "{}").get("mod_ids", [])
        mods = []
        for uid in uids:
            mod_id = int(uid) & 0xFFFFFFFF
            if os.path.exists(_path("nexus", "mods", str(mod_id), "files.json")):
                mods.append({"id": str(uid), "game_id": str(int(uid) >> 32), "name": f"Mod {mod_id}", "summary": "", "status": "published",
                             "thumbnail_url": None, "adult_content": False})
        _json(flow, 200, {"data": {"mods": mods}})
        return True
    m = re.fullmatch(r"/v3/mods/(\d+)/files", bare)
    if m:
        files = _read("nexus", "mods", str(int(m.group(1)) & 0xFFFFFFFF), "files.json")
        if files is None:
            _json(flow, 404, {"message": "not found"})
        else:
            flow.response = http.Response.make(200, files, {"Content-Type": "application/json"})
        return True
    m = re.fullmatch(r"/v3/mod-files/([^/]+)/versions", bare)
    if m:
        if os.path.exists(_path("nexus", "modfiles", m.group(1), "versions.fail")):
            _text(flow, 503, "injected failure")
            return True
        versions = _read("nexus", "modfiles", m.group(1), "versions.json")
        if versions is None:
            _json(flow, 404, {"message": "not found"})
        else:
            flow.response = http.Response.make(200, versions, {"Content-Type": "application/json"})
        return True
    m = re.fullmatch(r"/v3/mod-file-versions/(\d+)/download-repacked", bare)
    if m and method == "POST":
        vid = m.group(1)
        status = _read("nexus", "repacked", f"{vid}.status")
        if status:
            _json(flow, int(status.strip()), {"message": "injected failure"})
        elif _read_bytes("nexus", "cdn", "repacked", f"{vid}.zip") is not None:
            _json(flow, 200, {"download_url": f"https://cdn.livetest.invalid/repacked/{vid}.zip", "expires_at": "2099-01-01T00:00:00Z"})
        else:
            _json(flow, 404, {"message": "not repacked"})
        return True
    return False


def steam_workshop(flow, path):
    """QueryFiles and GetPublishedFileDetails. Returns True when answered."""
    if "/IPublishedFileService/QueryFiles/" in path:
        if os.path.exists(_path("steam", "queryfiles.fail")):
            _text(flow, 503, "injected failure")
        else:
            flow.response = http.Response.make(200, _read("steam", "queryfiles.json", default='{"response":{"total":0}}'), {"Content-Type": "application/json"})
        return True
    if "/ISteamRemoteStorage/GetPublishedFileDetails/" in path:
        form = parse_qs(flow.request.get_text())
        item_id = form.get("publishedfileids[0]", [""])[0]
        if os.path.exists(_path("steam", "details", f"{item_id}.reset")):
            flow.kill()
        elif os.path.exists(_path("steam", "details", f"{item_id}.fail")):
            _text(flow, 503, "injected failure")
        else:
            flow.response = http.Response.make(200, _read("steam", "details", f"{item_id}.json",
                                                          default='{"response":{"result":1,"resultcount":0,"publishedfiledetails":[]}}'),
                                               {"Content-Type": "application/json"})
        return True
    return False


async def request(flow: http.HTTPFlow) -> None:
    host = flow.request.pretty_host
    if host in CDN_HOSTS:
        delay = _read("nexus", "cdn", flow.request.path.split("?")[0].lstrip("/") + ".delay")
        if delay:
            await asyncio.sleep(float(delay.strip()))
    _request(flow)


def _request(flow: http.HTTPFlow) -> None:
    host = flow.request.pretty_host
    path = flow.request.path
    method = flow.request.method
    query = parse_qs(urlparse(path).query)
    _append("calls.log", f"{time.strftime('%H:%M:%S')} {method} {host}{path.split('?')[0]}")

    # Nexus Mods
    if host in CDN_HOSTS:
        nexus_cdn(flow, host, path)
        return
    if host == "api.nexusmods.com" and nexus_api(flow, path, method):
        return
    if host == "api.nexusmods.com" and path.startswith("/v1/users/validate.json"):
        key = flow.request.headers.get("apikey", "")
        user = nexus_user(key)
        if user is None:
            _json(flow, 401, {"message": "Please provide a valid API Key"})
            return
        uid, name = user
        _json(flow, 200, {"user_id": uid, "key": key, "name": name, "email": f"{name}@livetest.invalid",
                          "profile_url": f"https://avatars.livetest.invalid/{name}.png", "is_supporter": False, "is_premium": False})
        return
    if host == "api.nexusmods.com" and path.startswith("/v1/games/") and "/mods/" in path and path.split("?")[0].endswith(".json") \
            and "/files/" not in path and "/updated.json" not in path:
        # Mod info: owned by whoever asks, so a user can link any mod id as their own listing.
        user = nexus_user(flow.request.headers.get("apikey", ""))
        mod_id = int(path.split("?")[0].rsplit("/", 1)[1].removesuffix(".json"))
        uid, name = user or (0, "nobody")
        _json(flow, 200, {"name": f"Mod {mod_id}", "picture_url": "", "mod_id": mod_id, "version": "1.0.0", "created_timestamp": 0,
                          "updated_timestamp": 0, "author": name, "uploaded_by": name, "status": "published", "available": True,
                          "user": {"member_id": uid, "name": name}})
        return
    if host == "users.nexusmods.com" and path.startswith("/oauth/token"):
        form = parse_qs(flow.request.get_text())
        _append("calls.log", "  nexus oauth token code=%s has_verifier=%s" % (form.get("code", [""])[0], bool(form.get("code_verifier", [""])[0])))
        _json(flow, 400, {"error": "invalid_grant"})
        return

    # Steam
    if host == "steamcommunity.com" and path.startswith("/openid/login") and method == "POST":
        form = parse_qs(flow.request.get_text())
        _append("calls.log", "  check_authentication return_to=" + form.get("openid.return_to", [""])[0])
        mode = (_read("steam_mode", default="valid") or "valid").strip()
        if mode == "passthrough":
            return
        # Like Steam, a nonce verifies once: checking the same assertion again answers is_valid:false.
        nonce = form.get("openid.response_nonce", [""])[0]
        spent = nonce in (_read("steam", "nonces.txt", default="") or "").splitlines()
        if nonce:
            os.makedirs(_path("steam"), exist_ok=True)
            with open(_path("steam", "nonces.txt"), "a", encoding="utf-8") as f:
                f.write(nonce + "\n")
        if spent:
            _append("calls.log", "  check_authentication nonce already used: " + nonce)
        valid = mode == "valid" and not spent
        _text(flow, 200, f"ns:http://specs.openid.net/auth/2.0\nis_valid:{'true' if valid else 'false'}\n")
        return
    if host == "api.steampowered.com" and steam_workshop(flow, path):
        return
    if host == "api.steampowered.com":
        if "/ISteamUser/GetPlayerSummaries/" in path:
            sid = query.get("steamids", [""])[0]
            _json(flow, 200, {"response": {"players": [{"steamid": sid, "personaname": f"steam-{sid[-4:]}", "avatarfull": "https://avatars.livetest.invalid/s.png"}]}})
            return
        if "/IPlayerService/GetOwnedGames/" in path:
            _json(flow, 200, {"response": {"game_count": 0}})
            return

    # Discord
    if host == "discord.com":
        if path.startswith("/api/v10/oauth2/token"):
            form = parse_qs(flow.request.get_text())
            code = form.get("code", ["discord-0"])[0]
            _json(flow, 200, {"access_token": f"access-{code}", "refresh_token": f"refresh-{code}", "expires_in": 604800})
            return
        if path.startswith("/api/v10/oauth2/@me"):
            token = flow.request.headers.get("authorization", "").split(" ")[-1]
            code = token[len("access-"):] if token.startswith("access-") else "discord-0"
            uid = str(900000000000000000 + zlib.crc32(code.encode()))
            _json(flow, 200, {"user": {"id": uid, "username": code, "discriminator": "0"}})
            return
        if "/role-connection" in path and method == "PUT":
            _append("discord.jsonl", json.dumps({"kind": "role-connection", "body": flow.request.get_text()}))
            _json(flow, 200, {})
            return
        if path.startswith("/api/v10/users/@me/channels") and method == "POST":
            recipient = json.loads(flow.request.get_text() or "{}").get("recipient_id", "0")
            _json(flow, 200, {"id": f"dm-{recipient}"})
            return
        if path.startswith("/api/v10/channels/") and path.endswith("/messages") and method == "POST":
            body = json.loads(flow.request.get_text() or "{}")
            content = body.get("content", "")
            _append("discord.jsonl", json.dumps({"kind": "dm", "channel": path.split("/")[4], "length": len(content), "content": content,
                                                 "allowed_mentions": body.get("allowed_mentions")}))
            _json(flow, 400 if len(content) > 2000 else 200, {"id": "1"})
            return
        if path.startswith("/api/webhooks/") and method == "POST":
            body = json.loads(flow.request.get_text() or "{}")
            content = body.get("content", "")
            _append("discord.jsonl", json.dumps({"kind": "webhook", "length": len(content), "content": content,
                                                 "allowed_mentions": body.get("allowed_mentions")}))
            _json(flow, 400 if len(content) > 2000 else 204, {})
            return
        if path.startswith("/api/v10/applications/"):
            _json(flow, 200, [])
            return

    # GitHub
    if host == "github.com" and path.startswith("/login/oauth/access_token"):
        _json(flow, 200, {"access_token": "gh-access", "refresh_token": "gh-refresh", "expires_in": 28800,
                          "refresh_token_expires_in": 15897600, "token_type": "bearer", "scope": "read:user"})
        return
    if host == "api.github.com":
        if path.startswith("/user"):
            _json(flow, 200, {"id": 424242, "name": "gh-livetest", "login": "gh-livetest", "html_url": "https://github.com/gh-livetest", "avatar_url": ""})
            return
        if path.startswith("/repositories/") or (path.startswith("/repos/") and "/pulls" not in path):
            repo_id = path.split("/")[2].split("?")[0]
            _json(flow, 200, {"id": int(repo_id) if repo_id.isdigit() else 1, "full_name": f"livetest/repo-{repo_id}",
                              "html_url": f"https://github.com/livetest/repo-{repo_id}", "permissions": {"admin": True, "push": True}})
            return
        if path.startswith("/repos/") and "/pulls" in path:
            # Requested by full name, which this fake builds as livetest/repo-<id>.
            repo_id = path.split("/")[3].removeprefix("repo-")
            if _read("github", f"pulls_{repo_id}.fail") is not None:
                _text(flow, 503, "unavailable")
                return
            _json(flow, 200, json.loads(_read("github", f"pulls_{repo_id}.json", default="[]")))
            return

    # GOG
    if host == "auth.gog.com" and path.startswith("/token"):
        _append("calls.log", "  gog token raw query=" + (path.split("?", 1)[1] if "?" in path else ""))
        _json(flow, 400, {"error": "invalid_grant"})
        return

    # Crash reporter
    if host == "report.livetest.invalid":
        crash_reporter(flow, path)
        return

    # Webhook receiver
    if host == "otel.livetest.invalid":
        _append("otel.jsonl", json.dumps({"path": path.split("?")[0], "content_type": flow.request.headers.get("content-type", ""),
                                          "bytes": len(flow.request.raw_content or b"")}))
        flow.response = http.Response.make(200, b"", {"Content-Type": flow.request.headers.get("content-type", "application/x-protobuf")})
        return

    if host == "hooks.livetest.invalid":
        headers = {k.lower(): v for k, v in flow.request.headers.items()}
        _append("webhooks.jsonl", json.dumps({"path": path, "headers": headers, "body": flow.request.get_text()}))
        status = int((_read("hooks_status", default="200") or "200").strip())
        _text(flow, status, "ok")
        return

    _append("calls.log", "  BLOCKED")
    _text(flow, 503, "blocked by live-test proxy")
