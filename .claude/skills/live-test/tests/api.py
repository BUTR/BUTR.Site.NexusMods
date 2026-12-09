"""API robustness (A-1 .. A-4): endpoints that answered 500, error-level logging of plain misses, and a sweep of
every GET in the OpenAPI document with valid and malformed inputs that must never produce a 5xx.

Runs against a freshly reset stack.
"""
import json
import os

from livetest import *

SPEC = os.path.join(REPO, "src", "BUTR.Site.NexusMods.Server.json")

# Query values per parameter name: a valid one first, then malformed or out-of-range ones.
SCALARS = {
    "game-version": ["v1.2.3", "", "x" * 600], "module-id": ["Bannerlord.Harmony", "", "%", "x" * 600],
    "module-version": ["v1.0.0", "garbage"], "mod-name": ["a", "%_"], "exception-type": ["System.", ""],
    "mod-provider-type": ["NexusMods", "Steam", "Bogus", "0"], "link-type": ["ByStaff", "Bogus"],
    "since": ["2026-01-01T00:00:00Z", "notadate", "-1"], "limit": ["10", "0", "-1", "100000"],
    "mod-id": ["1", "-1", "abc"], "nexus-mods-mod-id": ["1", "-1", "abc", "99999999999"],
    "days": ["7", "0", "-1", "100000"], "from": ["2026-01-01", "garbage", "2026-12-31"], "to": ["2026-12-31", "1900-01-01"],
    "game-versions": ["v1.2.3", "garbage"], "module-ids": ["a"], "module-versions": ["garbage"], "mod-ids": ["1", "abc"],
    "search": ["a", "", "%"], "scope": ["0", "1", "-1", "abc"], "query": ["x"], "provider": ["NexusMods", "Bogus"],
    "tenant": ["1", "99", "abc"],
}
PAGING = [
    {},
    {"page": "1", "page-size": "10"},
    {"page": "0", "page-size": "0"},
    {"page": "-1", "page-size": "-5"},
    {"page": "999999", "page-size": "100000"},
    {"page": "1", "page-size": "10", "filters": "Bogus==x", "sorts": "-Bogus"},
    {"page": "1", "page-size": "10", "filters": "@=@=,,||", "sorts": ",,,-"},
    {"page": "1", "page-size": "10", "filters": "Module@=a@b@c"},
    {"page": "1", "page-size": "10", "filters": "Module@=x@notaversion"},
    {"page": "1", "page-size": "10", "filters": "GameVersion==v1.2.3,CreatedAt>=notadate"},
    {"page": "1", "page-size": "10", "filters": "CreatedAt>=2026-01-01"},
    {"page": "1", "page-size": "10", "filters": "Name@=*%_\\'\""},
]
PATH_VALUES = {
    "id": ["0", "abc", "00000000-0000-0000-0000-000000000000"],
    "integrationType": ["NexusMods", "Steam", "Bogus"],
    "modId": ["0", "abc", "00000000-0000-0000-0000-000000000000"],
    "subscriptionId": ["0", "abc", "00000000-0000-0000-0000-000000000000"],
}


def get_probes(spec):
    """(path, query) pairs: each query parameter alone with every listed value; paging endpoints also get PAGING."""
    for path, ops in spec["paths"].items():
        if "get" not in ops:
            continue
        params = ops["get"].get("parameters", [])
        query_names = [p["name"] for p in params if p["in"] == "query"]
        paths = [path]
        for name in (p["name"] for p in params if p["in"] == "path"):
            paths = [p.replace("{" + name + "}", v) for p in paths for v in PATH_VALUES.get(name, ["x"])]
        paging = "page" in query_names
        queries = list(PAGING) if paging else []
        for name in query_names:
            if name in ("page", "page-size", "filters", "sorts"):
                continue
            for v in SCALARS.get(name, ["x", ""]):
                queries.append({**({"page": "1", "page-size": "10"} if paging else {}), name: v})
        for p in paths:
            for q in queries or [{}]:
                yield p, q


def main():
    wait_up()
    reset_stack()
    alice = make_super_admin(register("alice"))
    bob = register("bob")

    # ---------------------------------------------------------------- A-1: manual user-to-module links list
    link_module(alice, bob, "ModA")
    link_module(alice, bob, "ModB")
    r = call("GET", "/api/v1/nexus-mods-user-to-module/paginated", token=alice.token, tenant=BANNERLORD,
             query={"link-type": "ByStaff", "page": "1", "page-size": "10"})
    check("A-1", "the manual user-to-module list answers 200 (was a 500 on every call)", r.status == 200, r)
    items = (r.value or {}).get("items") or []
    row = next((x for x in items if x.get("nexusModsUserId") == bob.id), None)
    check("A-1", "...with bob's row and both module ids", row and sorted(row["moduleIds"]) == ["ModA", "ModB"], items)
    check("A-1", "...and bob's user name instead of an empty one", row and row.get("nexusModsUsername") == "bob", row)
    for sorts in ("NexusModsUserId", "-NexusModsUserId", "NexusModsUsername"):
        r = call("GET", "/api/v1/nexus-mods-user-to-module/paginated", token=alice.token, tenant=BANNERLORD,
                 query={"link-type": "ByStaff", "page": "1", "page-size": "10", "sorts": sorts})
        check("A-1", f"...sorted by {sorts} it is not a 5xx", r.status < 500, r)

    # ---------------------------------------------------------------- A-2: required ids that are missing
    r = call("GET", "/api/v1/mods/releases", token=alice.token, tenant=BANNERLORD, query={"mod-provider-type": "NexusModsMod"})
    check("A-2", "releases without mod-id is a 400 (was a 500)", r.status == 400, r)
    r = call("GET", "/api/v1/mods/releases", token=alice.token, tenant=BANNERLORD, query={"mod-provider-type": "NexusModsMod", "mod-id": "1"})
    check("A-2", "...with mod-id it answers 200", r.status == 200, r)
    r = call("GET", "/api/v1/nexus-mods-mod/raws", token=alice.token, tenant=BANNERLORD)
    check("A-2", "raws without nexus-mods-mod-id is a 400", r.status == 400, r)

    # ---------------------------------------------------------------- A-3: a missing crash report is a quiet 404
    position = app_log_mark()
    r = call("GET", "/api/v1/reports/0123456789ABCDEF.html", tenant=BANNERLORD)
    check("A-3", "a crash report the reporter does not have is a 404", r.status == 404, r)
    errors = [line for line in app_log_since(position) if " ERR]" in line or " FTL]" in line]
    check("A-3", "...and logs no error", not errors, errors[:3])

    # ---------------------------------------------------------------- A-4: no GET answers 5xx
    with open(SPEC, encoding="utf-8") as f:
        spec = json.load(f)
    failures, count = [], 0
    for path, query in get_probes(spec):
        for tenant in (BANNERLORD, None):
            r = call("GET", path, token=alice.token, tenant=tenant, query=query)
            count += 1
            if r.status >= 500:
                failures.append((path, query, tenant, r.status))
    check("A-4", f"no GET endpoint answers 5xx across {count} probes", not failures, failures[:10])

    return summary()


if __name__ == "__main__":
    sys.exit(main())
