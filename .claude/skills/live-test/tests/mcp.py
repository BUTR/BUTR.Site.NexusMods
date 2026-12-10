"""MCP crash-triage tools (/mcp) over a real database: visibility of every new parameter, the event feed's cursor,
since_time and enrichment, date ranges with counts, and the batch calls (M-1 .. M-20).

Alice maintains AliceMod and Bob maintains BobMod. Alice has two fresh reports of one fingerprint (FA) and one report
uploaded 200 days ago (FB), which the ingest job picks up now, like the re-ingest of 2026-12-09; Bob has one (FC).
"""
import json
import time
import uuid

from livetest import *

DAY = 86400


def iso(seconds_ago):
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() - seconds_ago))


def mcp(apikey, tool, **arguments):
    body = {"jsonrpc": "2.0", "id": 1, "method": "tools/call", "params": {"name": tool, "arguments": arguments}}
    r = call("POST", "/mcp", apikey=apikey, tenant=BANNERLORD, body=body, headers={"Accept": "application/json, text/event-stream"})
    assert r.status == 200, (tool, r)
    text = r.body if isinstance(r.body, str) else json.dumps(r.body)
    # Streamable HTTP answers with one SSE message.
    payload = next((line[len("data:"):].strip() for line in text.splitlines() if line.startswith("data:")), text)
    message = json.loads(payload)
    assert "result" in message, (tool, message)
    return json.loads(message["result"]["content"][0]["text"])


def report(exception_type, module, frames):
    return crash_report(exception_type=exception_type, frames=frames, modules=((module, "v1.0.0", None),), involved=(module,))


def publish_dated(reports_and_ages):
    files = publish_reports([r for r, _ in reports_and_ages])
    index_rel = f"crashreports/{BANNERLORD}/index.json"
    index = json.loads(read_mock(index_rel))
    ages = {r["id"]: age for r, age in reports_and_ages}
    for entry in index:
        if entry["id"] in ages:
            entry["date"] = time.strftime("%Y-%m-%dT%H:%M:%S+00:00", time.gmtime(time.time() - ages[entry["id"]]))
    write_mock(index_rel, index)
    return files


def fingerprint_of(report_id):
    return psql(f"SELECT fingerprint FROM crash_report.crash_report_search WHERE id = '{report_id}'")


def main():
    wait_up()
    admin = make_super_admin(register("mcpadmin"))
    alice, bob = register("mcpalice"), register("mcpbob")
    link_module(admin, alice, "AliceMod")
    link_module(admin, bob, "BobMod")
    create_api_key(alice)
    create_api_key(bob)

    a1 = report("System.NullReferenceException", "AliceMod", ("at AliceMod.A.Do()", "at AliceMod.B.Run()"))
    a2 = report("System.NullReferenceException", "AliceMod", ("at AliceMod.A.Do()", "at AliceMod.B.Run()"))
    a3 = report("System.InvalidOperationException", "AliceMod", ("at AliceMod.C.Old()",))
    b1 = report("System.NullReferenceException", "BobMod", ("at BobMod.A.Do()",))
    publish_dated([(a1, 600), (a2, 300), (a3, 200 * DAY), (b1, 300)])
    ok, error = run_job(admin, "CrashReportProcessorJob")
    check("M-0", "ingest job succeeds", ok is True, error)

    fa, fb, fc = fingerprint_of(a1["id"]), fingerprint_of(a3["id"]), fingerprint_of(b1["id"])
    check("M-0", "fingerprints computed, FA shared by a1 and a2", fa and fb and fc and fingerprint_of(a2["id"]) == fa and len({fa, fb, fc}) == 3, (fa, fb, fc))

    # list_my_mods
    mods = mcp(alice.api_key, "list_my_mods")
    check("M-1", "list_my_mods: Alice's module ids are hers only", mods["moduleIds"] == ["AliceMod"] and mods["directModuleIds"] == ["AliceMod"], mods)

    # list_new_crash_reports
    feed = mcp(alice.api_key, "list_new_crash_reports", since_time=iso(DAY))
    created = [e for e in feed["events"] if e["type"] == "crash_report.created"]
    ids = {e["data"]["CrashReportId"] for e in created}
    check("M-2", "since_time alone: Alice gets her three reports and not Bob's", ids == {a1["id"], a2["id"], a3["id"]}, ids)
    check("M-3", "caught up: hasMore false, nextCursor null, cursor = last event", feed["hasMore"] is False and feed["nextCursor"] is None and feed["cursor"] == feed["events"][-1]["id"], {k: feed[k] for k in ("hasMore", "nextCursor", "cursor")})
    by_id = {e["data"]["CrashReportId"]: e["data"] for e in created}
    fresh, old = by_id[a1["id"]], by_id[a3["id"]]
    check("M-4", "event data: current fingerprint, Unresolved status, modules", fresh["CurrentFingerprint"] == fa and fresh["FingerprintStatus"] == "Unresolved" and fresh["TopModule"] == "AliceMod" and fresh["InvolvedModuleIds"] == ["AliceMod"], fresh)
    check("M-5", "event data: upload time and IsBackfill split fresh and 200-day-old reports", fresh["IsBackfill"] is False and old["IsBackfill"] is True and old["UploadedAt"] < fresh["UploadedAt"], (fresh, old))

    again = mcp(alice.api_key, "list_new_crash_reports", since_cursor=feed["cursor"])
    check("M-6", "resuming from the cursor when caught up returns nothing and the same cursor", again["events"] == [] and again["cursor"] == feed["cursor"] and again["hasMore"] is False, again)

    unknown = mcp(alice.api_key, "list_new_crash_reports", since_cursor=str(uuid.uuid4()))
    check("M-7", "an unknown since_cursor is an error, not a restart", "is not an event in the feed" in unknown.get("error", ""), unknown)

    paged = mcp(alice.api_key, "list_new_crash_reports", since_time=iso(DAY), limit=1)
    check("M-8", "limit=1: hasMore true and nextCursor = cursor", paged["hasMore"] is True and paged["nextCursor"] == paged["cursor"] == paged["events"][0]["id"], paged)

    bob_feed = mcp(bob.api_key, "list_new_crash_reports", since_time=iso(DAY))
    bob_ids = {e["data"]["CrashReportId"] for e in bob_feed["events"]}
    check("M-9", "Bob's feed holds only Bob's report", bob_ids == {b1["id"]}, bob_ids)

    rest = call("GET", "/api/v1/events", apikey=alice.api_key, tenant=BANNERLORD, query={"since": str(uuid.uuid4())})
    check("M-10", "REST /events still restarts on an unknown cursor (unchanged)", rest.status == 200 and len(rest.value["events"]) > 0 and "hasMore" not in rest.value, rest)

    # search_crash_reports with a range
    week = mcp(alice.api_key, "search_crash_reports", created_from=iso(7 * DAY), include_total=True)
    check("M-11", "search created_from: Alice's two fresh reports, total 2", week["total"] == 2 and {x["id"] for x in week["items"]} == {a1["id"], a2["id"]}, week)
    leak = mcp(alice.api_key, "search_crash_reports", module="BobMod", created_from=iso(365 * DAY), include_total=True)
    check("M-12", "search with Bob's module and a range shows Alice nothing", leak["total"] == 0 and leak["items"] == [], leak)
    plain = mcp(alice.api_key, "search_crash_reports")
    check("M-13", "search without new parameters is still a bare array", isinstance(plain, list) and len(plain) == 3, plain)

    # list_fingerprints with a range
    groups = mcp(alice.api_key, "list_fingerprints", active_from=iso(7 * DAY), sort="count_in_range")
    check("M-14", "list_fingerprints this week: only FA, countInRange 2 next to count 2", [(g["fingerprint"], g["countInRange"], g["count"]) for g in groups] == [(fa, 2, 2)], groups)
    year = mcp(alice.api_key, "list_fingerprints", active_from=iso(365 * DAY), active_to=iso(0), sort="count_in_range")
    check("M-15", "list_fingerprints this year: FA (2) before FB (1), never FC", [(g["fingerprint"], g["countInRange"]) for g in year] == [(fa, 2), (fb, 1)], year)
    window = mcp(alice.api_key, "list_fingerprints", active_from=iso(201 * DAY), active_to=iso(199 * DAY))
    check("M-16", "a range around the old upload: FB with countInRange 1", [(g["fingerprint"], g["countInRange"]) for g in window] == [(fb, 1)], window)

    # batch summaries and resolve
    summaries = mcp(alice.api_key, "get_fingerprint_summaries", fingerprints=[fa, fb, fc, "bad-fp"])
    items = {i["fingerprint"]: i for i in summaries["items"]}
    check("M-17", "get_fingerprint_summaries: per-item summary or error",
          items[fa]["summary"]["count"] == 2 and "summary" in items[fb] and "not visible" in items[fc]["error"] and items["bad-fp"]["error"].startswith("Not a fingerprint"), summaries)

    resolved = mcp(alice.api_key, "resolve_fingerprints", fingerprints=[fa, fc, "bad-fp"], status="Known", comment="batch")
    check("M-18", "resolve_fingerprints: FA set, FC and bad-fp failed", resolved["resolved"] == 1 and resolved["failed"] == 2 and [i["ok"] for i in resolved["items"]] == [True, False, False], resolved)
    rows = psql_rows("SELECT fingerprint, status, comment FROM crash_report.crash_report_fingerprint ORDER BY fingerprint")
    check("M-19", "only Alice's FA row was written", len(rows) == 1 and rows[0][0] == fa and rows[0][2] == "batch", rows)

    after = mcp(alice.api_key, "list_new_crash_reports", since_time=iso(DAY))
    statuses = {e["data"]["CrashReportId"]: e["data"]["FingerprintStatus"] for e in after["events"] if e["type"] == "crash_report.created"}
    bob_view = mcp(bob.api_key, "get_fingerprint_summaries", fingerprints=[fa, fc])
    bob_items = {i["fingerprint"]: i for i in bob_view["items"]}
    check("M-20", "feed shows Alice's new status; Bob sees neither FA nor Alice's status",
          statuses[a1["id"]] == "Known" and statuses[a3["id"]] == "Unresolved" and "error" in bob_items[fa] and bob_items[fc]["summary"]["status"] == "Unresolved",
          (statuses, bob_view))

    return summary()


if __name__ == "__main__":
    sys.exit(main())
