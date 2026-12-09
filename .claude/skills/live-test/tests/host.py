"""Server host and public API (review section 6, H-1 .. H-5).

H-1 and H-4 talk to the public anonymous endpoints the way released clients and browser links do. H-2, H-3 and H-5
restart the server with extra settings through set_app_env (OTLP export to the fake collector, Production with a CORS
origin and trusted proxies) and restore the defaults at the end.
"""
import json
import time
import uuid

from livetest import *

HTML = "<html><body><h1>Live test crash report</h1></body></html>"


def post_json(path, body, tenant=BANNERLORD, query=None, headers=None):
    return call("POST", path, tenant=tenant, query=query, raw=json.dumps(body).encode(), headers=headers)


def content_type(r):
    return (r.headers.get("content-type") or "").split(";")[0].strip()


def check_h1():
    score_body = {"gameVersion": "v1.2.12", "modules": [{"moduleId": "Bannerlord.Harmony", "moduleVersion": "v2.3.3"}]}
    new = post_json("/api/v1/mods-analyzer/compatibility-score", score_body)
    old = post_json("/api/v1/mods-analyzer/compatibility-scores", score_body)
    check("H-1", "old compatibility-scores route answers like the new one",
          old.status == 200 and content_type(old) == "application/json" and old.body == new.body and isinstance(old.body, dict) and "modules" in old.body,
          (old, new))
    no_tenant = post_json("/api/v1/mods-analyzer/compatibility-scores", score_body, tenant=None)
    check("H-1", "...and still requires the Tenant header, as the old server did", no_tenant.status == 400, no_tenant)

    report = crash_report(exception_type="System.MissingMethodException", message="Method not found",
                          modules=(("ModA", "v1.0.0", None),), involved=("ModA",))
    path = "/api/v1/crash-reports-analyzer/diagnostics"
    legacy = post_json(path, report)
    check("H-1", "old diagnostics request (JSON model, no ?version) is served",
          legacy.status == 200 and isinstance(legacy.body, dict) and {"suggestions", "moduleSuggestions", "moduleUpdates"} <= set(legacy.body), legacy)
    current = post_json(path, report, query={"version": 14})
    check("H-1", "new diagnostics request (?version=14, raw body) still works on the same path",
          current.status == 200 and isinstance(current.body, dict) and "moduleSuggestions" in current.body, current)
    legacy_types = [x.get("type") for x in (legacy.body or {}).get("moduleSuggestions", [])]
    current_types = [x.get("type") for x in (current.body or {}).get("moduleSuggestions", [])]
    check("H-1", "legacy enum values are camelCase, the current contract's PascalCase",
          legacy_types and all(t and t[0].islower() for t in legacy_types) and all(t and t[0].isupper() for t in current_types),
          (legacy_types, current_types))

    for query in ({"version": 0}, {"version": "abc"}, {"version": ""}, {"version": 300}):
        r = post_json(path, report, query=query)
        check("H-1", f"diagnostics with {query} is a 400, not version 0", r.status == 400, r)
    r = call("POST", path, tenant=BANNERLORD, raw=b"not json at all")
    check("H-1", "raw text without ?version is a 400 (needs the JSON model)", r.status == 400, r)
    r = post_json(path, {"id": "x"})
    check("H-1", "JSON without a version is a 400", r.status == 400, r)

    for route in ("/api/v1/exposed-mods/nexus-mods-mod/paginated", "/api/v1/nexus-mods-article/paginated"):
        r = call("POST", route, tenant=BANNERLORD, body={})
        check("H-1", f"removed endpoint {route} stays removed (404)", r.status == 404, r)


def check_h4():
    file_id = uuid.uuid4().hex[:16].upper()
    write_mock(f"crashreports/{BANNERLORD}/{file_id}.html", HTML)
    path = f"/api/v1/reports/{file_id}.html"

    r = call("GET", path, query={"tenant": BANNERLORD})
    check("H-4", "browser link with ?tenant= returns the report as text/html",
          r.status == 200 and content_type(r) == "text/html" and r.body == HTML, (r, r.headers.get("content-type")))
    r = call("GET", path, tenant=BANNERLORD)
    check("H-4", "...and with the Tenant header", r.status == 200 and content_type(r) == "text/html", r)
    r = call("GET", path, tenant=BANNERLORD, headers={"Accept": "text/html,application/xhtml+xml,*/*;q=0.8"})
    check("H-4", "...with a browser Accept header (was 406)", r.status == 200 and content_type(r) == "text/html", r)
    r = call("GET", path)
    check("H-4", "no tenant at all is a 400", r.status == 400, r)
    r = call("GET", path, query={"tenant": RIMWORLD})
    check("H-4", "a non-public tenant in the query is a 403", r.status == 403, r)
    r = call("GET", path, query={"tenant": 99})
    check("H-4", "an unknown tenant in the query is a 400", r.status == 400, r)
    r = call("GET", f"/api/v1/reports/{uuid.uuid4().hex[:16].upper()}.html", query={"tenant": BANNERLORD})
    check("H-4", "an unknown report is a 404", r.status == 404, r)

    # Kestrel decodes %23/%3F/%2F in the route value; none of it may reshape the crash-reporter request.
    for crafted in ("getallfilenames%23", "getallfilenames%3F", "..%2Fgetallfilenames", "x%2F..%2Fgetallfilenames"):
        m = mark()
        r = call("GET", f"/api/v1/reports/{crafted}.html", query={"tenant": BANNERLORD})
        reached = [line for line in since(m).splitlines() if "report.livetest.invalid" in line]
        check("H-4", f"a crafted id ({crafted}) is a 404 and never reaches the crash reporter", r.status == 404 and not reached, (r, reached))


def otel_exports():
    return jsonl_since(0, "otel.jsonl")


def wait_for_exports(predicate, timeout):
    end = time.time() + timeout
    while time.time() < end:
        if predicate(otel_exports()):
            return True
        time.sleep(2)
    return predicate(otel_exports())


def check_h2():
    call("GET", "/api/v1/crash-reports/stats", tenant=BANNERLORD)
    time.sleep(8)
    check("H-2", "without an Oltp section nothing is exported", otel_exports() == [], otel_exports()[:3])

    collector = "http://otel.livetest.invalid"
    set_app_env({
        "Oltp__TracingEndpoint": f"{collector}/v1/traces", "Oltp__TracingProtocol": "HttpProtobuf",
        "Oltp__LoggingEndpoint": f"{collector}/v1/logs", "Oltp__LoggingProtocol": "HttpProtobuf",
        "Oltp__MetricsEndpoint": f"{collector}/v1/metrics", "Oltp__MetricsProtocol": "HttpProtobuf",
    })
    register("otel")
    call("GET", "/api/v1/crash-reports/stats", tenant=BANNERLORD)
    for signal, timeout in (("traces", 30), ("logs", 30), ("metrics", 90)):
        ok = wait_for_exports(lambda rows: any(r["path"] == f"/v1/{signal}" and r["bytes"] > 0 for r in rows), timeout)
        check("H-2", f"{signal} are exported to the configured OTLP endpoint", ok, sorted({r["path"] for r in otel_exports()}))
    check("H-2", "...as OTLP/HTTP protobuf", otel_exports() and all(r["content_type"].startswith("application/x-protobuf") for r in otel_exports()),
          {r["content_type"] for r in otel_exports()})
    set_app_env(None)


FRONTEND = "https://frontend.livetest.invalid"


def preflight(origin):
    return call("OPTIONS", "/api/v1/nexus-mods/register-via-api-key", headers={
        "Origin": origin, "Access-Control-Request-Method": "POST",
        "Access-Control-Request-Headers": "authorization,content-type,tenant,x-api-key"})


def check_h5_cors():
    set_app_env({"ASPNETCORE_ENVIRONMENT": "Production"})
    r = preflight(FRONTEND)
    check("H-5", "Production without a Cors section sends no CORS headers", "access-control-allow-origin" not in r.headers, r.headers)

    set_app_env({"ASPNETCORE_ENVIRONMENT": "Production", "Cors__AllowedOrigins__0": FRONTEND})
    r = preflight(FRONTEND)
    allowed = {h.strip().lower() for h in r.headers.get("access-control-allow-headers", "").split(",")}
    check("H-5", "preflight from the configured origin is allowed",
          r.status in (200, 204) and r.headers.get("access-control-allow-origin") == FRONTEND, (r.status, r.headers))
    check("H-5", "...with the Tenant, X-Api-Key, Authorization and Content-Type request headers",
          {"tenant", "x-api-key", "authorization", "content-type"} <= allowed, allowed)
    r = call("GET", "/api/v1/crash-reports/stats", tenant=BANNERLORD, headers={"Origin": FRONTEND})
    check("H-5", "an actual request exposes Authentication-Refresh",
          "authentication-refresh" in r.headers.get("access-control-expose-headers", "").lower(), r.headers)
    r = preflight("https://elsewhere.livetest.invalid")
    check("H-5", "another origin gets no CORS headers", "access-control-allow-origin" not in r.headers, r.headers)

    set_app_env(None)
    r = preflight("http://localhost:5173")
    check("H-5", "Development still allows the local frontend", r.headers.get("access-control-allow-origin") in ("*", "http://localhost:5173"), r.headers)


def anonymous_burst(forwarded_for, count):
    statuses = []
    for _ in range(count):
        r = call("POST", "/api/v1/nexus-mods/register-via-api-key", body={"apiKey": "nope"}, headers={"X-Forwarded-For": forwarded_for})
        statuses.append(r.status)
    return statuses


UNTRUSTED_PROXY_LOG = "X-Forwarded-For was left unprocessed"


def check_h5_proxies():
    restart_app()  # fresh rate-limit buckets
    log = app_log_mark()
    first = anonymous_burst("203.0.113.7", 31)
    other = anonymous_burst("203.0.113.8", 1)
    check("H-5", "untrusted proxy: X-Forwarded-For is ignored, so a second client shares the spent bucket",
          first[-1] == 429 and 429 not in first[:30] and other == [429], (first[-3:], other))
    warnings = " ".join(app_log_since(log)).count(UNTRUSTED_PROXY_LOG)
    check("H-5", "...and the server logs the misconfiguration once", warnings == 1, warnings)

    set_app_env({"ForwardedHeaders__KnownNetworks__0": "0.0.0.0/0", "ForwardedHeaders__KnownNetworks__1": "::/0"})
    log = app_log_mark()
    first = anonymous_burst("203.0.113.7", 31)
    other = anonymous_burst("203.0.113.8", 1)
    check("H-5", "trusted proxy network: each forwarded client gets its own bucket",
          first[-1] == 429 and 429 not in first[:30] and other != [429], (first[-3:], other))
    check("H-5", "...with no misconfiguration logged", UNTRUSTED_PROXY_LOG not in " ".join(app_log_since(log)))
    set_app_env(None)


def main():
    wait_up()
    reset_stack()
    try:
        check_h1()
        check_h4()
        check_h2()
        check_h5_cors()
        check_h5_proxies()
    finally:
        set_app_env(None)
    return summary()


if __name__ == "__main__":
    sys.exit(main())
