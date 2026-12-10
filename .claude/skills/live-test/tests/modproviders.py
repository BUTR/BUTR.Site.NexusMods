"""Mod provider processing (review section 5, M-1 .. M-8; second bug hunt, M-9 .. M-14; parser hardening, M-15 .. M-18).

Drives the Nexus Mods file pipeline (updated.json -> v3 mod files -> versions -> repacked / original archives on a
range-serving CDN) and the Steam Workshop walk through the faked providers in mocks/mocks.py, injecting the provider
failures each finding describes. SteamDepot has dummy credentials in the live-test config; no workshop item served
here has a content manifest, so the depot client is never asked to log in.
"""
import io
import json
import os
import random
import time
import threading
import zipfile
from concurrent.futures import ThreadPoolExecutor

from livetest import *

NEXUS = BANNERLORD
UPDATES_JOB = "NexusModsModFileUpdatesProcessorJob"
FULL_JOB = "NexusModsModFileProcessorJob"
STEAM_JOB = "SteamWorkshopItemProcessorJob"

DEFERRED, HAS_MODULES, FAILED = "3", "1", "2"


def submodule_xml(module_id):
    return f"""<Module>
  <Id value="{module_id}" />
  <Name value="{module_id}" />
  <Version value="v1.0.0" />
  <Official value="false" />
  <SingleplayerModule value="true" />
  <MultiplayerModule value="false" />
  <DependedModules />
  <SubModules />
</Module>"""


def archive(module_id, big=False):
    """A zip with one Bannerlord manifest. big=True puts 2 MB of stored filler after it, so the manifest lies outside
    the 1 MB tail the parser prefetches and has to be read with a body range request."""
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w") as z:
        z.writestr(f"Modules/{module_id}/SubModule.xml", submodule_xml(module_id), compress_type=zipfile.ZIP_DEFLATED)
        if big:
            z.writestr(f"Modules/{module_id}/bin/filler.bin", random.Random(1).randbytes(2 * 1024 * 1024), compress_type=zipfile.ZIP_STORED)
    return buffer.getvalue()


def archive_with_buried_manifest(module_id):
    """A zip whose manifest sits between two 2 MB stored fillers: outside both the first read window and the tail
    prefetch. The manifest is padded past one 16 KB read window, so opening the entry succeeds and the parser itself
    hits the next range. Returns the bytes and the manifest's local header offset."""
    manifest = submodule_xml(module_id) + "\n<!-- " + "x" * (200 * 1024) + " -->\n"
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w") as z:
        z.writestr(f"Modules/{module_id}/bin/a.bin", random.Random(2).randbytes(2 * 1024 * 1024), compress_type=zipfile.ZIP_STORED)
        z.writestr(f"Modules/{module_id}/SubModule.xml", manifest, compress_type=zipfile.ZIP_STORED)
        z.writestr(f"Modules/{module_id}/bin/b.bin", random.Random(3).randbytes(2 * 1024 * 1024), compress_type=zipfile.ZIP_STORED)
        offset = z.getinfo(f"Modules/{module_id}/SubModule.xml").header_offset
    return buffer.getvalue(), offset


def zip_of(entries, method=zipfile.ZIP_DEFLATED):
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w") as z:
        for name, data in entries:
            z.writestr(name, data, compress_type=method)
    return buffer.getvalue()


def put_object(rel, data):
    path = mock_path("nexus", "cdn", *rel.split("/"))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(data)


def iso(ts):
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(ts))


def add_mod(mod_id, groups):
    """groups: [(mod_file_id, last_upload_ts, [(file_id, version_id, uploaded_ts)])]."""
    write_mock(f"nexus/mods/{mod_id}/files.json", {"data": {"mod_files": [
        {"id": mf, "name": f"Group {mf}", "is_active": True, "last_file_uploaded_at": iso(last), "versions_count": len(versions)}
        for mf, last, versions in groups]}})
    for mf, _, versions in groups:
        write_mock(f"nexus/modfiles/{mf}/versions.json", {"data": {"versions": [
            {"id": str(vid), "game_scoped_id": str(fid), "name": "Main", "version": "1.0", "category": "main",
             "uploaded_at": iso(up), "is_primary": True}
            for fid, vid, up in versions]}})


def set_updated(*mods):
    """mods: [(mod_id, latest_upload_ts)] for both updated.json periods."""
    rows = [{"mod_id": m, "latest_file_update": int(t), "latest_mod_activity": int(t)} for m, t in mods]
    write_mock("nexus/updated_1w.json", rows)
    write_mock("nexus/updated_1m.json", rows)


def file_row(mod_id, file_id):
    rows = psql_rows("SELECT status, attempt_count, extract(epoch FROM date_of_processing)::bigint FROM mod.mod_processed_file "
                     f"WHERE mod_provider_type = 1 AND mod_id = '{mod_id}' AND mod_provider_file_id = '{file_id}'")
    return (rows[0][0], int(rows[0][1]), int(rows[0][2])) if rows else None


def exposed(mod_id, module_id):
    return psql(f"SELECT count(*) FROM mod.mod_linked_module WHERE mod_provider_type = 1 AND mod_id = '{mod_id}' AND module_id = '{module_id}'") == "1"


def last_result(job):
    return psql(f"SELECT coalesce(result, '') FROM quartz.quartz_log WHERE job_name = '{job}' ORDER BY fire_time_utc DESC LIMIT 1")


def main():
    wait_up()
    reset_stack()
    alice = make_super_admin(register("alice"))
    now = time.time()
    two_hours_ago = now - 2 * 3600

    # ------------------------------------------------------------------ M-2: failed updated.json
    write_mock("nexus/updated.fail", "")
    ok, error = run_job(alice, UPDATES_JOB)
    check("M-2", "updates job with updated.json down reports failure", ok is False, (ok, error))
    check("M-2", "...and says why", "updated.json" in last_result(UPDATES_JOB), last_result(UPDATES_JOB))
    position = mark()
    ok, error = run_job(alice, FULL_JOB)
    check("M-2", "full run with updated.json down reports failure", ok is False, (ok, error))
    check("M-2", "...and does not walk the mod id space", "/v3/mods/batch" not in since(position), since(position)[-400:])
    remove_mock("nexus/updated.fail")

    # ------------------------------------------------------------------ M-7: rate-limit headers
    for mod_id, mode in ((9101, "none"), (9102, "spent")):
        write_mock("nexus/ratelimit", mode)
        add_mod(mod_id, [(f"mf{mod_id}", two_hours_ago, [(mod_id + 1000, mod_id + 2000, two_hours_ago)])])
        put_object(f"repacked/{mod_id + 2000}.zip", archive(f"Rl{mod_id}"))
        set_updated((mod_id, two_hours_ago))
        ok, error = run_job(alice, UPDATES_JOB)
        row = file_row(mod_id, mod_id + 1000)
        check("M-7", f"rate-limit headers '{mode}': updated.json is still used and the file processed",
              ok is True and row is not None and row[0] == HAS_MODULES and exposed(mod_id, f"Rl{mod_id}"), (ok, error, row))
    remove_mock("nexus/ratelimit")

    # ------------------------------------------------------------------ M-3: transient CDN failure vs the attempt cap
    mod_id, file_id, vid = 9201, 5201, 7201
    add_mod(mod_id, [("mf9201", two_hours_ago, [(file_id, vid, two_hours_ago)])])
    put_object(f"repacked/{vid}.zip", archive("Transient9201", big=True))
    write_mock(f"nexus/cdn/repacked/{vid}.zip.status", "503")
    set_updated((mod_id, two_hours_ago))
    for i in range(1, 5):
        ok, error = run_job(alice, UPDATES_JOB)
        row = file_row(mod_id, file_id)
        check("M-3", f"run {i} with the CDN answering 503: file deferred, no attempt spent",
              ok is True and row is not None and row[0] == DEFERRED and row[1] == 0, (ok, error, row))
    remove_mock(f"nexus/cdn/repacked/{vid}.zip.status")
    ok, error = run_job(alice, UPDATES_JOB)
    row = file_row(mod_id, file_id)
    check("M-3", "once the CDN recovers the file is processed and its module exposed",
          ok is True and row is not None and row[0] == HAS_MODULES and exposed(mod_id, "Transient9201"), (ok, error, row))

    # The archive opens (first window and tail are served); only the manifest's own range fails, inside the parser.
    mod_id, file_id, vid = 9202, 5202, 7202
    data, manifest_offset = archive_with_buried_manifest("Buried9202")
    add_mod(mod_id, [("mf9202", two_hours_ago, [(file_id, vid, two_hours_ago)])])
    put_object(f"repacked/{vid}.zip", data)
    write_mock(f"nexus/cdn/repacked/{vid}.zip.failrange", f"{manifest_offset + 1}-{manifest_offset + 400 * 1024}")
    set_updated((mod_id, two_hours_ago))
    for i in range(1, 3):
        ok, error = run_job(alice, UPDATES_JOB)
        row = file_row(mod_id, file_id)
        check("M-3", f"run {i} with only the manifest's range failing: file deferred, no attempt spent",
              ok is True and row is not None and row[0] == DEFERRED and row[1] == 0, (ok, error, row))
    remove_mock(f"nexus/cdn/repacked/{vid}.zip.failrange")
    ok, error = run_job(alice, UPDATES_JOB)
    row = file_row(mod_id, file_id)
    check("M-3", "...and once it is served the module is exposed",
          ok is True and row is not None and row[0] == HAS_MODULES and exposed(mod_id, "Buried9202"), (ok, error, row))

    # ------------------------------------------------------------------ M-1: failed version listing
    mod_id, three_hours_ago = 9301, now - 3 * 3600
    add_mod(mod_id, [("mfA9301", three_hours_ago, [(5301, 7301, three_hours_ago)]),
                     ("mfB9301", three_hours_ago, [(5302, 7302, three_hours_ago)])])
    put_object("repacked/7301.zip", archive("GroupA9301"))
    put_object("repacked/7302.zip", archive("GroupB9301"))
    write_mock("nexus/modfiles/mfA9301/versions.fail", "")
    set_updated((mod_id, three_hours_ago))
    ok, error = run_job(alice, UPDATES_JOB)
    b = file_row(mod_id, 5302)
    check("M-1", "a run whose listing of group A fails reports it", ok is False, (ok, error))
    check("M-1", "...still processes group B", b is not None and b[0] == HAS_MODULES, b)
    check("M-1", "...but does not record the pass as complete", b is not None and b[2] < now - 86400, b)
    remove_mock("nexus/modfiles/mfA9301/versions.fail")
    ok, error = run_job(alice, UPDATES_JOB)
    a = file_row(mod_id, 5301)
    check("M-1", "next run lists group A again and processes its file",
          ok is True and a is not None and a[0] == HAS_MODULES and exposed(mod_id, "GroupA9301"), (ok, error, a))
    check("M-1", "...and the complete pass records the current time", a is not None and a[2] > now - 3600, a)

    # ------------------------------------------------------------------ M-5: mirror ignoring Range
    mod_id, file_id, vid = 9401, 5401, 7401
    add_mod(mod_id, [("mf9401", two_hours_ago, [(file_id, vid, two_hours_ago)])])
    put_object(f"orig/{file_id}.zip", archive("Mirror9401", big=True))
    write_mock(f"nexus/cdn/orig/{file_id}.zip.status", "503")
    write_mock(f"nexus/cdn/orig/{file_id}.zip.norange", "")
    write_mock(f"nexus/links/{file_id}.json", [{"URI": f"https://cf-files.livetest.invalid/orig/{file_id}.zip"},
                                               {"URI": f"https://mirror.livetest.invalid/orig/{file_id}.zip"}])
    set_updated((mod_id, two_hours_ago))
    position = mark()
    ok, error = run_job(alice, UPDATES_JOB)
    row = file_row(mod_id, file_id)
    check("M-5", "primary fails mid-archive, mirror ignores Range: its bytes are refused and the file deferred",
          ok is True and row is not None and row[0] == DEFERRED and row[1] == 0, (ok, error, row))
    check("M-5", "...after the mirror was actually tried", "mirror.livetest.invalid" in since(position))

    # ------------------------------------------------------------------ M-4: stalled CDN
    mod_id, file_id, vid = 9501, 5501, 7501
    add_mod(mod_id, [("mf9501", two_hours_ago, [(file_id, vid, two_hours_ago)])])
    put_object(f"repacked/{vid}.zip", archive("Stall9501"))
    write_mock(f"nexus/cdn/repacked/{vid}.zip.delay", "25")
    set_updated((mod_id, two_hours_ago))
    started = time.time()
    ok, error = run_job(alice, UPDATES_JOB, timeout=240)
    row = file_row(mod_id, file_id)
    check("M-4", "a CDN that never answers times out per request: the run finishes and the file is deferred",
          ok is True and row is not None and row[0] == DEFERRED and row[1] == 0, (ok, error, row, round(time.time() - started)))
    remove_mock(f"nexus/cdn/repacked/{vid}.zip.delay")

    # ------------------------------------------------------------------ M-8: Steam Workshop enumeration errors
    psql("INSERT INTO mod.mod_listing (tenant, mod_provider_type, provider_mod_id, link_type, name) VALUES "
         f"({NEXUS}, 2, '111', 4, 'Empty details'), ({NEXUS}, 2, '222', 4, 'Details down')")  # 4 = BySystem
    write_mock("steam/queryfiles.fail", "")
    write_mock("steam/details/222.reset", "")
    position = mark()
    ok, error = run_job(alice, STEAM_JOB, timeout=300)
    result = last_result(STEAM_JOB)
    check("M-8", "the walk failure does not stop the known-item lookups", since(position).count("GetPublishedFileDetails") >= 2, since(position)[-600:])
    check("M-8", "a failed workshop listing and a failed item lookup are reported, not fatal",
          ok is False and "Listing workshop items of app 261550" in result and "Workshop Item Id: 222" in result, (ok, error, result[:600]))
    check("M-8", "...and an item with no details is skipped instead of throwing", "Index was outside" not in (result + (error or "")), result[:600])

    # ------------------------------------------------------------------ M-9: NUL in a Stardew manifest
    STARDEW = 3
    good = json.dumps({"UniqueID": "lt.Good9601", "Name": "Good", "Version": "1.0.0", "Author": "lt"})
    bad = '{"UniqueID": "lt.Bad9601", "Name": "Bad", "Version": "1.0.0", "Description": "nul' + "\\" + 'u0000here"}'
    add_mod(9601, [("mf9601", two_hours_ago, [(9611, 9621, two_hours_ago), (9612, 9622, two_hours_ago)])])
    put_object("repacked/9621.zip", zip_of([("Good/manifest.json", good)]))
    put_object("repacked/9622.zip", zip_of([("Bad/manifest.json", bad)]))
    set_updated((9601, two_hours_ago))
    log = app_log_mark()
    ok, error = run_job(alice, UPDATES_JOB, tenant=STARDEW)
    check("M-9", "a Stardew mod whose manifest escapes NUL is processed on the first run", ok is True, (ok, error, last_result(UPDATES_JOB)[:400]))
    check("M-9", "...its good file is recorded with modules", (file_row(9601, 9611) or ("",))[0] == HAS_MODULES and exposed(9601, "lt.Good9601"), file_row(9601, 9611))
    check("M-9", "...the NUL file is recorded too", file_row(9601, 9612) is not None, file_row(9601, 9612))
    check("M-9", "...and Postgres never saw the NUL (no 22P05)", not any("22P05" in line for line in app_log_since(log)))

    # ------------------------------------------------------------------ M-10: blank module ids
    def blank_id(module_id):
        return submodule_xml("PLACEHOLDER").replace('<Id value="PLACEHOLDER" />', f'<Id value="{module_id}" />')

    add_mod(9701, [("mf9701", two_hours_ago, [(9711, 9721, two_hours_ago), (9712, 9722, two_hours_ago), (9713, 9723, two_hours_ago), (9714, 9724, two_hours_ago)])])
    for vid, module_id in ((9721, ""), (9722, "   "), (9723, "\t")):
        put_object(f"repacked/{vid}.zip", zip_of([(f"Modules/B{vid}/SubModule.xml", blank_id(module_id))]))
    put_object("repacked/9724.zip", archive("Good9701"))
    set_updated((9701, two_hours_ago))
    ok, error = run_job(alice, UPDATES_JOB)
    check("M-10", "a mod with blank module ids still exposes its good module", exposed(9701, "Good9701"), (ok, error, last_result(UPDATES_JOB)[:400]))
    check("M-10", "...and no blank module id is stored",
          psql("SELECT count(*) FROM mod.mod_linked_module WHERE mod_id = '9701' AND btrim(module_id, E' \\t') = ''") == "0"
          and psql("SELECT count(*) FROM mod.mod_to_release WHERE mod_id = '9701' AND btrim(module_id, E' \\t') = ''") == "0",
          psql_rows("SELECT '[' || module_id || ']' FROM mod.mod_linked_module WHERE mod_id = '9701'"))
    viewer = register("viewer")
    r = call("GET", "/api/v1/mod-to-module/exposed-paginated", token=viewer.token, tenant=NEXUS,
             query={"mod-provider-type": "NexusModsMod", "page": 1, "page-size": 100, "filters": "ModId==9701", "sorts": ""})
    listed = [m.get("moduleId") or "" for x in ((r.value or {}).get("items") or []) for m in x.get("modules") or []]
    check("M-10", "...nor listed in exposed-paginated", r.status == 200 and listed == ["Good9701"], (r.status, listed))

    # ------------------------------------------------------------------ M-14: no epoch timestamps when the mod's created time is 0
    check("M-14", "an exposure's created time falls back to the upload time when Nexus Mods reports 0",
          psql("SELECT count(*) FROM mod.mod_linked_module WHERE mod_id = '9701' AND date_of_creation < '2000-01-01'") == "0"
          and psql("SELECT count(*) FROM mod.mod_linked_module WHERE mod_id = '9701'") != "0",
          psql_rows("SELECT module_id, date_of_creation FROM mod.mod_linked_module WHERE mod_id = '9701'"))

    # ------------------------------------------------------------------ M-11: both file jobs on one mod at once
    owner = register("owner")
    link_module(alice, owner, "Dist9801")
    good_xml = submodule_xml("Dist9801")
    add_mod(9801, [("mf9801", two_hours_ago, [(9811, 9821, two_hours_ago), (9812, 9822, two_hours_ago)])])
    put_object("repacked/9821.zip", zip_of([("Modules/Dist9801/SubModule.xml", good_xml)]))
    put_object("repacked/9822.zip", zip_of([("Modules/Broken/SubModule.xml", "<Module><Id value=")]))
    for vid in (9821, 9822):
        write_mock(f"nexus/cdn/repacked/{vid}.zip.delay", "3")
    set_updated((9801, two_hours_ago))
    before = psql("SELECT now() - interval '1 second'")
    try:
        triggered = []
        threads = [threading.Thread(target=lambda j=job: triggered.append(call("POST", "/api/v1/quartz/Triggers", token=alice.token, tenant=NEXUS, query={"job-id": j}).status))
                   for job in (UPDATES_JOB, FULL_JOB)]
        [t.start() for t in threads]
        [t.join() for t in threads]
        end = time.time() + 240
        runs = []
        while time.time() < end:
            runs = psql_rows(f"SELECT job_name FROM quartz.quartz_log WHERE job_group = '{NEXUS}' AND fire_time_utc > '{before}' "
                             f"AND job_name IN ('{UPDATES_JOB}', '{FULL_JOB}') AND job_run_time IS NOT NULL AND is_success IS NOT NULL")
            if len({r[0] for r in runs}) == 2:
                break
            time.sleep(2)
    finally:
        for vid in (9821, 9822):
            remove_mock(f"nexus/cdn/repacked/{vid}.zip.delay")
    check("M-11", "both file jobs triggered together finish", triggered == [200, 200] and len({r[0] for r in runs}) == 2, (triggered, runs))
    broken = file_row(9801, 9812)
    # A pass that finds the file recorded by the other since it read the state skips it, so 1 or 2 attempts.
    check("M-11", "the failing file counts at most one attempt per pass", broken is not None and 1 <= broken[1] <= 2,
          (broken, psql_rows("SELECT mod_provider_file_id, status, attempt_count FROM mod.mod_processed_file WHERE mod_id = '9801'"), last_result(UPDATES_JOB)[:300]))
    time.sleep(5)
    sent = psql(f"SELECT count(*) FROM \"user\".notification_delivery WHERE user_id = '{owner.id}' AND body LIKE '%9801%'")
    check("M-11", "...and the module's owner is told once that another author distributes it", sent == "1", sent)

    # ------------------------------------------------------------------ M-12: tModLoader archives are read by range
    TMOD = 5

    def s7(text):
        raw, out = text.encode(), bytearray()
        n = len(raw)
        while n >= 0x80:
            out.append((n & 0x7F) | 0x80)
            n >>= 7
        out.append(n)
        return bytes(out) + raw

    def tmod(name, total):
        head = b"TMOD" + s7("2024.1.0.0") + b"\0" * 20 + b"\0" * 256 + (0).to_bytes(4, "little") + s7(name) + s7("1.0.0") + (0).to_bytes(4, "little")
        return head + b"\0" * (total - len(head))

    add_mod(9901, [("mf9901", two_hours_ago, [(9911, 9921, two_hours_ago)])])
    put_object("repacked/9921.zip", zip_of([("Mods/LtStored.tmod", tmod("LtStored", 20 * 1024 * 1024))], method=zipfile.ZIP_STORED))
    set_updated((9901, two_hours_ago))
    position = mark()
    ok, error = run_job(alice, UPDATES_JOB, tenant=TMOD, timeout=300)
    requests = since(position).count("repacked/9921.zip")
    check("M-12", "a stored 20 MB .tmod is read", ok is True and (file_row(9901, 9911) or ("",))[0] == HAS_MODULES, (ok, error, file_row(9901, 9911)))
    check("M-12", "...with a handful of CDN range requests, not one per buffer", 0 < requests <= 10, requests)

    add_mod(9902, [("mf9902", two_hours_ago, [(9912, 9922, two_hours_ago)])])
    put_object("repacked/9922.zip", zip_of([("Mods/LtBroken.tmod", tmod("LtBroken", 4 * 1024 * 1024))], method=zipfile.ZIP_STORED))
    write_mock("nexus/cdn/repacked/9922.zip.status", "503")
    set_updated((9902, two_hours_ago))
    try:
        run_job(alice, UPDATES_JOB, tenant=TMOD, timeout=300)
    finally:
        remove_mock("nexus/cdn/repacked/9922.zip.status")
    row = file_row(9902, 9912)
    check("M-12", "a transport failure inside a .tmod defers the file instead of failing it", row is not None and row[0] == DEFERRED and row[1] == 0, row)

    # ------------------------------------------------------------------ M-13: identical link requests at once
    linker = register("linker")
    staff_query = {"user-integration-type": "NexusMods", "user-id": str(nexus_user_id("linker")), "module-id": "Parallel9951"}
    pairs = [
        ("user mod link", lambda: call("POST", "/api/v1/user/mods/NexusModsMod/9951", token=linker.token, tenant=NEXUS)),
        ("staff user-to-module", lambda: call("POST", "/api/v1/nexus-mods-user-to-module", token=alice.token, tenant=NEXUS, query=staff_query)),
        ("staff user-to-mod", lambda: call("POST", "/api/v1/link-manager/user-to-mod", token=alice.token, tenant=NEXUS, body={
            "userIntegrationType": "NexusMods", "userId": str(nexus_user_id("linker")), "provider": "NexusModsMod", "providerModId": "9951"})),
        ("staff mod-to-user", lambda: call("POST", "/api/v1/nexus-mods-mod-to-user", token=alice.token, tenant=NEXUS, query={
            "user-integration-type": "NexusMods", "user-id": str(nexus_user_id("linker")), "mod-id": "9951"})),
    ]
    for name, fn in pairs:
        barrier = threading.Barrier(6)

        def go(_, fn=fn, barrier=barrier):
            barrier.wait()
            return fn().status

        with ThreadPoolExecutor(6) as ex:
            codes = list(ex.map(go, range(6)))
        check("M-13", f"6 identical {name} requests at once never answer 5xx", all(c < 500 for c in codes) and 200 in codes, codes)

    # ------------------------------------------------------------------ M-15, M-16: hostile RimWorld About.xml
    def about(package_id, extra=""):
        return f"<ModMetaData><packageId>{package_id}</packageId><name>{package_id}</name>{extra}</ModMetaData>"

    # 100k levels overflowed the stack of the recursive About.xml walk and killed the server on every run.
    deep = about("lt.deep", "<extra>" + "<a>" * 100_000 + "x" + "</a>" * 100_000 + "</extra>")
    entities = '<!ENTITY lol0 "lollollollollollollollollollol">' + "".join(f'<!ENTITY lol{i} "{("&lol" + str(i - 1) + ";") * 10}">' for i in range(1, 10))
    bomb = f'<?xml version="1.0"?><!DOCTYPE ModMetaData [{entities}]>' + about("lt.bomb", "<description>&lol9;</description>")
    add_mod(9961, [("mf9961", two_hours_ago, [(9971, 9981, two_hours_ago), (9972, 9982, two_hours_ago), (9973, 9983, two_hours_ago)])])
    put_object("repacked/9981.zip", zip_of([("Deep/About/About.xml", deep)]))
    put_object("repacked/9982.zip", zip_of([("Bomb/About/About.xml", bomb)]))
    put_object("repacked/9983.zip", zip_of([("Good/About/About.xml", about("lt.good9961"))]))
    set_updated((9961, two_hours_ago))
    ok, error = run_job(alice, UPDATES_JOB, tenant=RIMWORLD)
    check("M-15", "a run over an About.xml nested 100k deep completes", ok is not None, (ok, error))
    check("M-15", "...the deep file is recorded as failed with an attempt", file_row(9961, 9971) and file_row(9961, 9971)[:2] == (FAILED, 1), file_row(9961, 9971))
    check("M-16", "an About.xml with a DTD entity bomb is recorded as failed with an attempt", file_row(9961, 9972) and file_row(9961, 9972)[:2] == (FAILED, 1), file_row(9961, 9972))
    check("M-15", "...the good file of the same run is still processed", (file_row(9961, 9973) or ("",))[0] == HAS_MODULES and exposed(9961, "lt.good9961"), file_row(9961, 9973))
    check("M-15", "...and the server still answers", call("GET", "/api/v1/steam/open-id-url").status == 200)

    # ------------------------------------------------------------------ M-17: per-file manifest budget
    many = zip_of([(f"Modules/Many{i}/SubModule.xml", submodule_xml(f"Many{i}")) for i in range(2001)])
    add_mod(9962, [("mf9962", two_hours_ago, [(9974, 9984, two_hours_ago)])])
    put_object("repacked/9984.zip", many)
    set_updated((9962, two_hours_ago))
    ok, error = run_job(alice, UPDATES_JOB)
    check("M-17", "a file with more manifests than the per-file budget is failed with an attempt, not deferred",
          file_row(9962, 9974) and file_row(9962, 9974)[:2] == (FAILED, 1), (file_row(9962, 9974), last_result(UPDATES_JOB)[:300]))
    check("M-17", "...and none of its modules are stored", psql("SELECT count(*) FROM mod.mod_to_release WHERE mod_id = '9962'") == "0")

    # ------------------------------------------------------------------ M-18: LZMA header asking for a 3.75 GB dictionary
    lzma_zip = bytearray(zip_of([("Modules/Lzma9963/SubModule.xml", submodule_xml("Lzma9963"))], method=zipfile.ZIP_LZMA))
    data_at = 30 + int.from_bytes(lzma_zip[26:28], "little") + int.from_bytes(lzma_zip[28:30], "little")
    lzma_zip[data_at + 5:data_at + 9] = (0xF0000000).to_bytes(4, "little")  # version(2) + props size(2) + lc/lp/pb(1), then the dictionary size
    add_mod(9963, [("mf9963", two_hours_ago, [(9975, 9985, two_hours_ago)])])
    put_object("repacked/9985.zip", bytes(lzma_zip))
    set_updated((9963, two_hours_ago))
    ok, error = run_job(alice, UPDATES_JOB)
    check("M-18", "an LZMA entry declaring a 3.75 GB dictionary is refused and the file failed",
          file_row(9963, 9975) and file_row(9963, 9975)[:2] == (FAILED, 1), (file_row(9963, 9975), last_result(UPDATES_JOB)[:400]))
    check("M-18", "...and the server still answers", call("GET", "/api/v1/steam/open-id-url").status == 200)

    return summary()


if __name__ == "__main__":
    sys.exit(main())
