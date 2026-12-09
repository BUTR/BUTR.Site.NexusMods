"""Quartz run logs: a run's log lines are readable while it runs, stored when it ends, and unfinished rows of a stopped
process read as interrupted. A stalled CDN download keeps the Nexus Mods updates job running long enough to watch."""
import time

from livetest import *
from modproviders import add_mod, archive, put_object, set_updated

UPDATES_JOB = "NexusModsModFileUpdatesProcessorJob"


def latest_row(job, group=BANNERLORD):
    rows = psql_rows("SELECT quartz_log_id, run_instance_id, coalesce(is_success::text, 'null') FROM quartz.quartz_log "
                     f"WHERE job_name = '{job}' AND job_group = '{group}' ORDER BY fire_time_utc DESC LIMIT 1")
    return (int(rows[0][0]), rows[0][1], rows[0][2]) if rows else None


def output(user, log_id, after=0, tenant=BANNERLORD):
    return call("GET", f"/api/v1/quartz-job/{log_id}/Output", token=user.token, tenant=tenant, query={"after": after})


def paginated_ids(user, status):
    r = call("GET", "/api/v1/quartz-job/paginated", token=user.token, tenant=BANNERLORD,
             query={"page": 1, "page-size": 100, "filters": "", "sorts": "-FireTimeUtc", "status": status})
    return r.status, {int(x["logId"]) for x in (r.value or {}).get("items") or []}


def main():
    wait_up()
    reset_stack()
    alice = make_super_admin(register("alice"))

    # ------------------------------------------------------------------ a finished run's log is stored
    write_mock(f"crashreports/{BANNERLORD}/listing.fail", "")
    ok, error = run_job(alice, "CrashReportProcessorJob")
    remove_mock(f"crashreports/{BANNERLORD}/listing.fail")
    check("logs", "a run whose listing fails ends failed", ok is False, (ok, error))
    log_id, run_id, _ = latest_row("CrashReportProcessorJob")
    r = output(alice, log_id)
    lines = (r.value or {}).get("lines") or []
    check("logs", "its log holds the error the handler logged", r.status == 200 and any(
        l["level"] == "Error" and "Crash report processing stopped" in l["message"] for l in lines), (r.status, lines[:5]))
    check("logs", "...is not live, and numbers its lines from 1", r.value and r.value["isLive"] is False and lines and int(lines[0]["number"]) == 1, r.value)
    check("logs", "...and is stored once, gzipped", psql(
        f"SELECT count(*) FROM quartz.quartz_output WHERE run_instance_id = '{run_id}' AND line_count = {len(lines)} AND substring(content from 1 for 2) = '\\x1f8b'::bytea") == "1")
    r2 = output(alice, log_id, after=len(lines))
    check("logs", "reading after the last line returns nothing", r2.status == 200 and r2.value["lines"] == [], r2)

    # ------------------------------------------------------------------ a running run's log is read live
    now = time.time()
    mod_id, file_id, vid = 9601, 5601, 7601
    add_mod(mod_id, [("mf9601", now - 7200, [(file_id, vid, now - 7200)])])
    put_object(f"repacked/{vid}.zip", archive("Live9601"))
    write_mock(f"nexus/cdn/repacked/{vid}.zip.delay", "12")
    set_updated((mod_id, now - 7200))
    r = call("POST", "/api/v1/quartz/Triggers", token=alice.token, tenant=BANNERLORD, query={"job-id": UPDATES_JOB})
    check("live", "the updates job is triggered", r.status == 200, r)

    running = None
    end = time.time() + 30
    while time.time() < end and running is None:
        row = latest_row(UPDATES_JOB)
        if row and row[2] == "null":
            running = row
        else:
            time.sleep(0.5)
    check("live", "the run's row appears unfinished while the CDN stalls", running is not None, latest_row(UPDATES_JOB))
    if running:
        log_id, run_id, _ = running
        r = call("GET", "/api/v1/quartz/Executing", token=alice.token, tenant=BANNERLORD)
        check("live", "/quartz/Executing lists the run", r.status == 200 and run_id in (r.value or []), r)
        status, ids = paginated_ids(alice, "Running")
        check("live", "status=Running lists it", status == 200 and log_id in ids, (status, ids))
        status, ids = paginated_ids(alice, "Interrupted")
        check("live", "...and status=Interrupted does not", status == 200 and log_id not in ids, (status, ids))
        r = output(alice, log_id)
        check("live", "its log is read live from the run's file", r.status == 200 and r.value["isLive"] is True, r)
        live_lines = len(r.value["lines"]) if r.value else 0

        finished = None
        end = time.time() + 120
        while time.time() < end and finished is None:
            row = latest_row(UPDATES_JOB)
            finished = row if row and row[0] == log_id and row[2] != "null" else None
            time.sleep(1)
        check("live", "the run finishes once the CDN times out", finished is not None, latest_row(UPDATES_JOB))
        time.sleep(1)
        r = output(alice, log_id)
        stored = r.value["lines"] if r.value else []
        check("live", "afterwards the stored log is served, no longer live, with every line seen live",
              r.status == 200 and r.value["isLive"] is False and len(stored) >= live_lines and len(stored) > 0, (r.status, live_lines, len(stored)))
        r = call("GET", "/api/v1/quartz/Executing", token=alice.token, tenant=BANNERLORD)
        check("live", "...and /quartz/Executing no longer lists the run", r.status == 200 and run_id not in (r.value or []), r)
    remove_mock(f"nexus/cdn/repacked/{vid}.zip.delay")

    # ------------------------------------------------------------------ an unfinished row of a stopped process
    psql("INSERT INTO quartz.quartz_log (tenant, run_instance_id, job_name, job_group, trigger_name, trigger_group, fire_time_utc, job_run_time, retry_count) "
         f"VALUES ({BANNERLORD}, 'ghost-1', 'CrashReportProcessorJob', '{BANNERLORD}', 'trigger-x', '{BANNERLORD}', now() - interval '1 hour', interval '0', 0)")
    ghost = int(psql("SELECT quartz_log_id FROM quartz.quartz_log WHERE run_instance_id = 'ghost-1'"))
    status, interrupted = paginated_ids(alice, "Interrupted")
    _, running_ids = paginated_ids(alice, "Running")
    check("interrupted", "an unfinished row no process runs is Interrupted, not Running",
          status == 200 and ghost in interrupted and ghost not in running_ids, (status, interrupted, running_ids))
    r = output(alice, ghost)
    check("interrupted", "...and has an empty, finished log", r.status == 200 and r.value == {"lines": [], "isLive": False, "isTruncated": False}, r)
    _, succeeded = paginated_ids(alice, "Succeeded")
    _, failed = paginated_ids(alice, "Failed")
    check("interrupted", "Succeeded and Failed exclude it", ghost not in succeeded and ghost not in failed)

    # ------------------------------------------------------------------ access and cleanup
    ok, error = run_job(alice, "NotificationDeliveryJob", group=0)
    global_log = latest_row("NotificationDeliveryJob", group=0)
    bob = register("bob")
    call("POST", "/api/v1/role-manager/grants", token=alice.token, tenant=BANNERLORD, body={"userId": bob.id, "role": "administrator", "integration": "NexusMods"})
    bob.refresh()
    r = output(bob, global_log[0])
    check("access", "a tenant administrator cannot read a global run's log", r.status == 404, r)
    r = output(alice, global_log[0])
    check("access", "...a super admin can", r.status == 200, r)
    r = output(bob, 999999)
    check("access", "an unknown execution is 404", r.status == 404, r)

    psql(f"UPDATE quartz.quartz_output SET date_added_utc = now() - interval '31 days' WHERE run_instance_id = '{global_log[1]}'")
    ok, error = run_job(alice, "QuartzLogHistoryManagerExecutionLogsJob", group=0)
    check("cleanup", "the global cleanup instance runs", ok is True, error)
    check("cleanup", "...and removes a global run's output older than 30 days",
          psql(f"SELECT count(*) FROM quartz.quartz_output WHERE run_instance_id = '{global_log[1]}'") == "0")

    return summary()


if __name__ == "__main__":
    sys.exit(main())
