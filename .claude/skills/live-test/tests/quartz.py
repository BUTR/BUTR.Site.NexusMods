"""Quartz execution log: each row gets its own id and the time it was written (both database defaults)."""
from livetest import *


def log_rows(where="TRUE"):
    return psql_rows("SELECT quartz_log_id, date_added_utc > now() - interval '10 minutes', job_name FROM quartz.quartz_log "
                     f"WHERE tenant = {BANNERLORD} AND {where} ORDER BY quartz_log_id")


def main():
    wait_up()
    reset_stack()
    alice = make_super_admin(register("alice"))

    for _ in range(3):
        ok, error = run_job(alice, "CrashReportProcessorJob")
        check("quartz", "job run succeeds", ok is True, error)

    rows = log_rows("job_name = 'CrashReportProcessorJob'")
    ids = [int(r[0]) for r in rows]
    check("quartz", "every log row gets a sequence id", rows and all(i > 0 for i in ids), rows)
    check("quartz", "...and ids are distinct", len(set(ids)) == len(ids), ids)
    check("quartz", "date_added_utc is the time the row was written, not the epoch", rows and all(r[1] == "t" for r in rows), rows)
    check("quartz", "the update half of the upsert (job finished) keeps the id", psql(
        "SELECT count(*) FROM quartz.quartz_log WHERE job_run_time IS NOT NULL AND quartz_log_id = 0") == "0")

    total = int(psql(f"SELECT count(*) FROM quartz.quartz_log WHERE tenant = {BANNERLORD}"))
    target = ids[0]
    r = call("DELETE", "/api/v1/quartz-job", token=alice.token, tenant=BANNERLORD, query={"job-id": target})
    check("quartz", "deleting one log entry succeeds", r.status == 200, r)
    after = int(psql(f"SELECT count(*) FROM quartz.quartz_log WHERE tenant = {BANNERLORD}"))
    check("quartz", "...and removes only that row", after == total - 1 and psql(f"SELECT count(*) FROM quartz.quartz_log WHERE quartz_log_id = {target}") == "0",
          (total, after))

    before = int(psql(f"SELECT count(*) FROM quartz.quartz_log WHERE tenant = {BANNERLORD} AND job_name = 'CrashReportProcessorJob'"))
    ok, error = run_job(alice, "QuartzLogHistoryManagerExecutionLogsJob")
    check("quartz", "the nightly log cleanup succeeds", ok is True, error)
    kept = int(psql(f"SELECT count(*) FROM quartz.quartz_log WHERE tenant = {BANNERLORD} AND job_name = 'CrashReportProcessorJob'"))
    check("quartz", "...and keeps rows younger than 30 days", kept == before, (before, kept))
    psql(f"UPDATE quartz.quartz_log SET date_added_utc = now() - interval '31 days' WHERE quartz_log_id = {ids[1]}")
    run_job(alice, "QuartzLogHistoryManagerExecutionLogsJob")
    check("quartz", "...while a row older than 30 days is removed", psql(f"SELECT count(*) FROM quartz.quartz_log WHERE quartz_log_id = {ids[1]}") == "0")

    # Global jobs run under tenant 0: a super admin's history lists them on any tenant, a tenant administrator's does not.
    ok, error = run_job(alice, "NotificationDeliveryJob", group=0)
    check("quartz", "the global NotificationDeliveryJob runs", ok is True, error)

    def history_jobs(user):
        r = call("GET", "/api/v1/quartz-job/paginated", token=user.token, tenant=BANNERLORD,
                 query={"page": 1, "page-size": 100, "filters": "", "sorts": "-DateAddedUtc"})
        return r.status, {x["jobName"] for x in (r.value or {}).get("items") or []}

    status, jobs = history_jobs(alice)
    check("quartz", "a super admin's job history lists the global NotificationDeliveryJob", status == 200 and "NotificationDeliveryJob" in jobs, (status, jobs))
    bob = register("bob")
    r = call("POST", "/api/v1/role-manager/grants", token=alice.token, tenant=BANNERLORD, body={"userId": bob.id, "role": "administrator", "integration": "NexusMods"})
    bob.refresh()
    status, jobs = history_jobs(bob)
    check("quartz", "...a tenant administrator's lists only the tenant's jobs",
          r.status == 200 and status == 200 and "CrashReportProcessorJob" in jobs and "NotificationDeliveryJob" not in jobs, (r, status, jobs))

    return summary()


if __name__ == "__main__":
    sys.exit(main())
