"""Paging, filtering and sorting (review section 4, D-2 .. D-5).

Ingests a set of crash reports whose sort keys tie, then pages through the public list endpoints with the filter and
sort DSL the frontend sends, and with input a client can send by hand.
"""
import json

from livetest import *

MARKER = "LiveTestMarker"
U32_MAX = 4294967295
SHARED_VERSION = "e1.2.3.0"


def paged(user, path, tenant=BANNERLORD, **query):
    q = {"page": query.pop("page", 1), "page-size": query.pop("page_size", 5)}
    q.update({k.replace("_", "-"): v for k, v in query.items()})
    return call("GET", path, token=user.token, tenant=tenant, query=q)


def items(r):
    return (r.value or {}).get("items") or []


def walk(user, path, key, tenant=BANNERLORD, **query):
    """Every page of a listing at page size 5. Returns (keys in page order, total count, statuses seen)."""
    keys, statuses, total, page = [], set(), None, 1
    while True:
        r = paged(user, path, tenant=tenant, page=page, page_size=5, **query)
        statuses.add(r.status)
        if r.status != 200:
            return keys, total, statuses
        total = r.value["metadata"]["totalCount"]
        page_items = items(r)
        keys += [key(x) for x in page_items]
        if not page_items or page >= r.value["metadata"]["totalPages"]:
            return keys, total, statuses
        page += 1


def main():
    wait_up()
    reset_stack()
    alice = make_super_admin(register("alice"))

    # 12 reports: one fingerprint of 6 and 6 fingerprints of 1, two GameVersions of 6 each, so the sorts tie heavily.
    reports = []
    for i in range(6):
        reports.append(crash_report(message=f"{MARKER} shared {i}", game_version=SHARED_VERSION))
    for i in range(6):
        reports.append(crash_report(exception_type=f"System.Livetest{i}Exception", message=f"{MARKER.upper()} single {i}" if i % 2 else f"other {i}",
                                    frames=(f"at Mod.Single{i}.Do()",), game_version="v1.0.0.0"))
    publish_reports(reports)
    ok, error = run_job(alice, "CrashReportProcessorJob")
    check("setup", "crash reports ingested", ok is True and psql("SELECT count(*) FROM crash_report.crash_report_search") == "12", error)
    all_ids = {r["id"] for r in reports}

    # ------------------------------------------------------------------ D-2 filters
    crash_list = "/api/v1/crash-reports/paginated"
    expected_marker = {r["id"] for r in reports if MARKER.lower() in r["exception"]["message"].lower()}
    db_marker = {row[0] for row in psql_rows(f"SELECT id FROM crash_report.crash_report_search WHERE exception ILIKE '%{MARKER}%'")}
    check("D-2", "fixture: the exception column carries the message", db_marker == expected_marker, (len(db_marker), len(expected_marker)))

    def filtered(filters):
        keys, total, statuses = walk(alice, crash_list, lambda x: x["id"], filters=filters, sorts="-CreatedAt")
        return set(keys), statuses

    got, st = filtered(f"Exception@=*{MARKER.lower()}")
    check("D-2", "@=* matches regardless of case", st == {200} and got == expected_marker, (st, len(got), len(expected_marker)))
    got, st = filtered(f"Exception@={MARKER.lower()}")
    check("D-2", "...while @= stays case-sensitive", st == {200} and got == set(), (st, len(got)))
    got, st = filtered(f"Exception!@=*{MARKER.lower()}")
    check("D-2", "!@=* returns the complement", st == {200} and got == all_ids - expected_marker, (st, len(got)))

    shared = {r["id"] for r in reports if r["metadata"]["gameVersion"] == SHARED_VERSION}
    got, st = filtered("GameVersion_=e1.2")
    check("D-2", "_= starts with", st == {200} and got == shared and len(shared) == 6, (st, len(got)))
    got, st = filtered("GameVersion!_=e1.2")
    check("D-2", "!_= returns rows that do NOT start with the value", st == {200} and got == all_ids - shared, (st, len(got)))
    got, st = filtered("GameVersion_-=.3.0")
    check("D-2", "_-= ends with", st == {200} and got == shared, (st, len(got)))
    got, st = filtered("GameVersion!_-=.3.0")
    check("D-2", "!_-= returns rows that do NOT end with the value", st == {200} and got == all_ids - shared, (st, len(got)))

    single1 = {r["id"] for r in reports if "Single1." in r["exception"]["callStack"]}
    single2 = {r["id"] for r in reports if "Single2." in r["exception"]["callStack"]}
    got, st = filtered("Exception@=Single1.|Single2.")
    check("D-2", "a|b values are ORed", st == {200} and got == single1 | single2 and len(single1) == 1 and len(single2) == 1, (st, len(got)))
    got, st = filtered("(Exception|Url)@=Single1.")
    check("D-2", "(a|b) names are ORed", st == {200} and got == single1, (st, len(got)))
    got, st = filtered("Exception!@=Single1.|Single2.")
    check("D-2", "a negated a|b term excludes both", st == {200} and got == all_ids - single1 - single2, (st, len(got)))

    # ------------------------------------------------------------------ D-3 ordering
    for sorts in ("GameVersion", "-GameVersion", "Status", "null", "Bogus"):
        keys, total, st = walk(alice, crash_list, lambda x: x["id"], sorts=sorts, filters="null")
        check("D-3", f"crash reports sorts={sorts}: every row exactly once across pages",
              st == {200} and total == 12 and len(keys) == 12 and set(keys) == all_ids, (st, total, len(keys), len(set(keys))))
    first = [x["id"] for x in items(paged(alice, crash_list, sorts="GameVersion", filters="null"))]
    again = [x["id"] for x in items(paged(alice, crash_list, sorts="GameVersion", filters="null"))]
    check("D-3", "a tied sort returns the same first page twice", first == again and len(first) == 5, (first, again))

    groups = int(psql("SELECT count(*) FROM crash_report.crash_report_group_search"))
    for sorts in ("Count", "-Count", "GameVersions", "null", "Bogus"):
        keys, total, st = walk(alice, "/api/v1/crash-reports/grouped", lambda x: x["fingerprint"], sorts=sorts, filters="null")
        check("D-3", f"grouped sorts={sorts}: every group exactly once across pages",
              st == {200} and total == groups == 7 and len(keys) == 7 and len(set(keys)) == 7, (st, total, groups, keys))

    for _ in range(2):
        run_job(alice, "CrashReportProcessorJob")
    # A tenant administrator: a super admin's history also lists global jobs, which cron keeps adding during the walk.
    tenant_admin = register("tenantadmin")
    r = call("POST", "/api/v1/role-manager/grants", token=alice.token, tenant=BANNERLORD,
             body={"userId": tenant_admin.id, "role": "administrator", "integration": "NexusMods"})
    assert r.status == 200, r
    tenant_admin.refresh()
    logs = int(psql(f"SELECT count(*) FROM quartz.quartz_log WHERE tenant = {BANNERLORD}"))
    psql(f"UPDATE quartz.quartz_log SET date_added_utc = (SELECT min(date_added_utc) FROM quartz.quartz_log) WHERE tenant = {BANNERLORD}")
    for sorts in ("DateAddedUtc", "null", "Bogus", "-FireTimeUtc"):
        keys, total, st = walk(tenant_admin, "/api/v1/quartz-job/paginated", lambda x: x["logId"], sorts=sorts, filters="null")
        check("D-3", f"quartz log sorts={sorts} with every date tied: every row exactly once",
              st == {200} and total == logs and len(keys) == logs and len(set(keys)) == logs, (st, total, logs, len(keys), len(set(keys))))

    # No listings here: these check that each sort and the frontend's Name search translate to SQL.
    for sorts in ("null", "Bogus", "Name", "-ProviderModId"):
        r = paged(alice, "/api/v1/user/mods/distributed-by-others", sorts=sorts, filters="Name@=*abc")
        check("D-3", f"distributed-by-others sorts={sorts}, Name@=* (provider + id tiebreaker) translates", r.status == 200, r)
        r = paged(alice, "/api/v1/user/mods/paginated", sorts=sorts, filters="null")
        check("D-3", f"user mods sorts={sorts} translates", r.status == 200, r)
    for path in ("/api/v1/app-user/mods-paginated", "/api/v1/app-user/mods-available-paginated"):
        for sorts in ("null", "-Name", "ModId"):
            r = paged(alice, path, sorts=sorts, filters="Name@=*abc", mod_provider_type="NexusModsMod")
            check("D-3", f"{path} sorts={sorts}, Name@=* translates", r.status == 200, r)
    for sorts in ("null", "ModId", "-ModId"):
        r = paged(alice, "/api/v1/nexus-mods-mod-to-user/paginated", sorts=sorts, filters="null")
        check("D-3", f"nexus-mods-mod-to-user sorts={sorts} translates", r.status == 200, r)

    # ------------------------------------------------------------------ D-5 page overflow
    for path in (crash_list, "/api/v1/crash-reports/grouped", "/api/v1/quartz-job/paginated",
                 "/api/v1/user/mods/paginated", "/api/v1/user/mods/distributed-by-others"):
        for page in (U32_MAX, 1_000_000_000):
            r = paged(alice, path, page=page, page_size=500, sorts="null", filters="null")
            check("D-5", f"{path} page={page} is an empty page, not a 500",
                  r.status == 200 and items(r) == [] and r.value["metadata"]["currentPage"] == page, r)

    # ------------------------------------------------------------------ D-4 ambient tenant
    # A request that creates a TenantId.None unit (the auth handler's token-state read, on every request) and then
    # reads tenant data must still see only its own tenant.
    rim = paged(alice, crash_list, tenant=RIMWORLD, sorts="null", filters="null")
    check("D-4", "a Rimworld request after the global token-state read sees no Bannerlord reports",
          rim.status == 200 and items(rim) == [] and rim.value["metadata"]["totalCount"] == 0, rim)
    bl = paged(alice, crash_list, tenant=BANNERLORD, sorts="null", filters="null")
    check("D-4", "...while the Bannerlord request sees its own", bl.status == 200 and bl.value["metadata"]["totalCount"] == 12, bl)

    return summary()


if __name__ == "__main__":
    sys.exit(main())
