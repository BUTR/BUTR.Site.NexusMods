"""Crash-report ingest, eventing, notifications and GitHub auto-resolve (review section 2, C-1 .. C-14; second bug hunt, C-15 .. C-21;
parser hardening, C-22 .. C-26).

Runs against a freshly reset stack. Everything external is faked by mocks/mocks.py: the crash reporter serves
reports written by publish_reports(), webhooks land in webhooks.jsonl, Discord messages in discord.jsonl.
"""
import hashlib
import hmac
import json
import time
import uuid
import zlib

from livetest import *

GITHUB_SECRET = "livetest-github-secret"
REPO_ID = 777


def wait_for(predicate, timeout=90, interval=1.0):
    end = time.time() + timeout
    value = predicate()
    while not value and time.time() < end:
        time.sleep(interval)
        value = predicate()
    return value


def fingerprint_of(report_id):
    return psql(f"SELECT fingerprint FROM crash_report.crash_report_search WHERE id = '{report_id}'")


def group(fp):
    rows = psql_rows(f"SELECT count, array_to_string(module_ids, ',') FROM crash_report.crash_report_group_search WHERE fingerprint = '{fp}'")
    return (int(rows[0][0]), rows[0][1].split(",") if rows[0][1] else []) if rows else None


def events(event_type, fp=None):
    where = f"type = '{event_type}'" + (f" AND payload->>'Fingerprint' = '{fp}'" if fp else "")
    return int(psql(f"SELECT count(*) FROM eventing.event WHERE {where}"))


def hooks_for(name):
    return [h for h in jsonl_since(0, "webhooks.jsonl") if h["path"].startswith(f"/{name}")]


def ingest(admin, tag="C-4"):
    ok, error = run_job(admin, "CrashReportProcessorJob")
    check(tag, "CrashReportProcessorJob run reports success", ok is True, error)


def github_webhook(payload, delivery=True):
    body = json.dumps(payload).encode()
    signature = "sha256=" + hmac.new(GITHUB_SECRET.encode(), body, hashlib.sha256).hexdigest()
    headers = {"X-GitHub-Event": "pull_request", "X-Hub-Signature-256": signature}
    if delivery:
        headers["X-GitHub-Delivery"] = str(uuid.uuid4())
    return call("POST", "/api/v1/github/webhook", raw=body, headers=headers)


def merged_pr(number, body, merged_at):
    return {"action": "closed", "repository": {"id": REPO_ID, "full_name": f"livetest/repo-{REPO_ID}"},
            "pull_request": {"number": number, "title": f"PR {number}", "body": body, "merged": True, "merged_at": merged_at}}


FIXED, UNRESOLVED = "6", "1"  # CrashReportFingerprintStatus


def resolution(user, fp):
    return psql(f"SELECT status FROM crash_report.crash_report_fingerprint WHERE user_id = '{user.id}' AND fingerprint = '{fp}'")


def iso_now():
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())


def main():
    wait_up()
    reset_stack()

    alice = make_super_admin(register("alice"))
    bob = register("bob")
    carol = register("carol")

    # bob: sees ModA directly, has a webhook and Discord DMs for new fingerprints.
    link_module(alice, bob, "ModA")
    bob.refresh()
    r = call("POST", "/api/v1/webhook-subscriptions", token=bob.token, tenant=BANNERLORD,
             body={"name": "bob", "url": "http://hooks.livetest.invalid/bob", "eventTypes": None, "secret": None})
    assert r.status == 200, r
    r = call("POST", "/api/v1/discord", token=bob.token, body={"code": "discord-bob"})
    assert r.status == 200, r
    bob.refresh()
    r = call("PUT", "/api/v1/user/notifications/preferences", token=bob.token, body={
        "preferences": [{"type": "NewCrashReportFingerprint", "email": False, "discord": True}],
        "discordMode": "DirectMessage", "discordWebhookUrl": None})
    assert r.status == 200, r
    bob_dm_channel = f"dm-{900000000000000000 + zlib.crc32(b'discord-bob')}"


    # ---------------------------------------------------------------- C-1, C-2, C-3: first batch
    frames_a = ("at ModA.Patches.Crash()", "at ModA.SubModule.OnTick()")
    f1 = [crash_report(frames=frames_a) for _ in range(3)]
    huge = crash_report(exception_type="System.InvalidOperationException", message="Z" * 6000, frames=frames_a)
    f2 = [huge, crash_report(exception_type="System.InvalidOperationException", message="short", frames=frames_a)]
    mod_c = crash_report(exception_type="System.ArgumentException", frames=("at ModC.Run()",),
                         modules=(("ModC", "v1.0.0", "https://www.nexusmods.com/mountandblade2bannerlord/mods/4242"),), involved=("ModC",))
    publish_reports(f1 + f2 + [mod_c])
    ingest(alice)
    fp1, fp2, fpc = fingerprint_of(f1[0]["id"]), fingerprint_of(f2[0]["id"]), fingerprint_of(mod_c["id"])
    check("C-1", "batch with 3 reports of one new fingerprint and 2 of another is fully ingested",
          psql("SELECT count(*) FROM crash_report.crash_report") == "6", psql("SELECT count(*) FROM crash_report.crash_report"))
    check("C-1", "group rows count every report of the batch", group(fp1) and group(fp1)[0] == 3 and group(fp2)[0] == 2, (group(fp1), group(fp2)))
    check("C-3", "one fingerprint.new event per new fingerprint, not per report",
          events("crash_report.fingerprint.new", fp1) == 1 and events("crash_report.fingerprint.new", fp2) == 1,
          (events("crash_report.fingerprint.new", fp1), events("crash_report.fingerprint.new", fp2)))
    check("C-2", "one crash_report.created event per report", events("crash_report.created") == 6, events("crash_report.created"))

    # Second batch: the fingerprint already has a group row (the C-1 crash).
    more = [crash_report(frames=frames_a) for _ in range(2)]
    publish_reports(more)
    ingest(alice, "C-1")
    check("C-1", "a later batch for an existing group updates it", group(fp1)[0] == 5, group(fp1))
    check("C-1", "...and its reports are searchable right away (no wait for the nightly reconcile)",
          psql(f"SELECT count(*) FROM crash_report.crash_report_search WHERE fingerprint = '{fp1}'") == "5")
    check("C-3", "a known fingerprint raises no new fingerprint.new", events("crash_report.fingerprint.new", fp1) == 1)

    # Overlapping run over the same listing: nothing is inserted, so nothing is raised.
    ingest(alice, "C-2")
    check("C-2", "re-running over already ingested reports raises no duplicate events",
          events("crash_report.created") == 8 and events("crash_report.fingerprint.new") == 3,
          (events("crash_report.created"), events("crash_report.fingerprint.new")))
    check("C-2", "...and does not inflate the group count", group(fp1)[0] == 5, group(fp1))

    # carol sees reports only through her Nexus Mods listing 4242 (no directly linked module). The listing row is
    # created by the first report that mentions the mod, so she links it now and a new ModC report follows.
    r = call("POST", "/api/v1/user/mods/NexusModsMod/4242", token=carol.token, tenant=BANNERLORD)
    check("C-9", "carol links Nexus Mods mod 4242 as her own listing", r.status == 200, r)
    carol.refresh()
    r = call("POST", "/api/v1/webhook-subscriptions", token=carol.token, tenant=BANNERLORD,
             body={"name": "carol", "url": "http://hooks.livetest.invalid/carol", "eventTypes": None, "secret": None})
    assert r.status == 200, r
    mod_c2 = crash_report(exception_type="System.ArgumentException", frames=("at ModC.Run()",),
                          modules=(("ModC", "v1.0.0", "https://www.nexusmods.com/mountandblade2bannerlord/mods/4242"),), involved=("ModC",))
    publish_reports([mod_c2])
    ingest(alice, "C-9")

    # ---------------------------------------------------------------- C-2 outbox: webhooks; C-9 recipients
    bob_expected = 7 + 2  # created events for ModA reports + their two new fingerprints
    got = wait_for(lambda: len(hooks_for("bob")) >= bob_expected, timeout=120)
    check("C-2", "bob's webhook receives every ModA event through the outbox", len(hooks_for("bob")) == bob_expected, len(hooks_for("bob")))
    time.sleep(3)
    check("C-2", "...exactly once each", len(hooks_for("bob")) == bob_expected, len(hooks_for("bob")))
    statuses = psql_rows("SELECT d.status, count(*) FROM eventing.webhook_delivery d JOIN eventing.webhook_subscription s "
                         "ON s.subscription_id = d.subscription_id WHERE s.name = 'bob' GROUP BY 1")
    check("C-2", "all of bob's webhook_delivery rows are Sent", statuses == [["2", str(bob_expected)]], statuses)
    carol_hooks = wait_for(lambda: hooks_for("carol"), timeout=60)
    check("C-9", "carol receives webhooks for reports involving her listing's mod", carol_hooks and all(fpc in h["body"] for h in carol_hooks),
          [h["body"][:120] for h in (carol_hooks or [])])
    check("C-9", "...and nothing for ModA reports she cannot see", all("ModA" not in h["body"] for h in (carol_hooks or [])))

    # ---------------------------------------------------------------- C-8: Discord notification size
    def bob_dms():
        return [m for m in jsonl_since(0, "discord.jsonl") if m.get("kind") == "dm" and m.get("channel") == bob_dm_channel]
    wait_for(lambda: len(bob_dms()) >= 2, timeout=120)
    dms = bob_dms()
    check("C-8", "bob gets one Discord DM per new fingerprint", dms and len(dms) == 2, dms)
    for m in dms or []:
        check("C-8", f"DM fits Discord's 2000-character limit ({m['length']})", m["length"] <= 2000)
    big = next((m for m in dms or [] if "ZZZZ" in m["content"]), None)
    check("C-8", "the oversized exception was truncated, with the report link before the exception text",
          big and "report.livetest.invalid" in big["content"] and big["content"].index("report.livetest.invalid") < big["content"].index("ZZZZ"),
          big["content"][:300] if big else None)
    check("C-8", "notification deliveries ended Succeeded",
          wait_for(lambda: psql("SELECT count(*) FROM \"user\".notification_delivery WHERE status <> 2 AND channel = 2") == "0", timeout=30),
          psql("SELECT status, attempts, coalesce(last_error,'') FROM \"user\".notification_delivery"))

    # ---------------------------------------------------------------- C-7: NUL in report content
    escaped = crash_report(exception_type="System.FormatException", message="bad\x00esc", frames=("at ModA.Nul()",))
    literal = crash_report(exception_type="System.FormatException", message="badNULlit", frames=("at ModA.Nul2()",))
    normal = crash_report(exception_type="System.FormatException", message="fine", frames=("at ModA.Nul3()",))
    publish_reports([escaped, literal, normal], raw={literal["id"]: json.dumps(literal).replace("badNULlit", "bad\x00lit")})
    ingest(alice, "C-7")
    check("C-7", "reports with a JSON \\u0000 escape and a literal NUL are ingested with the NUL stripped",
          psql("SELECT count(*) FROM crash_report.crash_report_search WHERE exception LIKE '%badesc%' OR exception LIKE '%badlit%'") == "2",
          psql("SELECT left(exception, 120) FROM crash_report.crash_report_search WHERE exception LIKE '%bad%'"))
    check("C-7", "the clean report of the same batch is ingested too",
          psql(f"SELECT count(*) FROM crash_report.crash_report WHERE id = '{normal['id']}'") == "1")

    # ---------------------------------------------------------------- C-14: per-file outage
    flaky = crash_report(exception_type="System.TimeoutException", frames=("at ModA.Flaky()",))
    file_id = publish_reports([flaky])[0]
    write_mock(f"crashreports/{BANNERLORD}/{file_id}.fail", "")
    ingest(alice, "C-14")
    row = psql(f"SELECT attempt_count FROM crash_report.crash_report_processed_file WHERE file_id = '{file_id}'")
    check("C-14", "a failed download is recorded with one attempt", row == "1", row)
    ingest(alice, "C-14")
    row = psql(f"SELECT attempt_count FROM crash_report.crash_report_processed_file WHERE file_id = '{file_id}'")
    check("C-14", "it is not retried before its backoff (1 h) has passed", row == "1", row)
    remove_mock(f"crashreports/{BANNERLORD}/{file_id}.fail")
    psql(f"UPDATE crash_report.crash_report_processed_file SET date_of_processing = now() - interval '2 hours' WHERE file_id = '{file_id}'")
    ingest(alice, "C-14")
    check("C-14", "after the backoff it is retried and ingested",
          psql(f"SELECT count(*) FROM crash_report.crash_report WHERE id = '{flaky['id']}'") == "1")
    check("C-14", "...and its failure record is cleared",
          psql(f"SELECT count(*) FROM crash_report.crash_report_processed_file WHERE file_id = '{file_id}'") == "0")

    # ---------------------------------------------------------------- C-4: a failed command fails the run
    write_mock(f"crashreports/{BANNERLORD}/listing.fail", "")
    ok, error = run_job(alice, "CrashReportProcessorJob", timeout=240)
    check("C-4", "a crash-reporter listing outage marks the run failed", ok is False, (ok, error))
    remove_mock(f"crashreports/{BANNERLORD}/listing.fail")

    # ---------------------------------------------------------------- C-7: a failure common to every write
    psql("CREATE OR REPLACE FUNCTION public.livetest_fail_event() RETURNS trigger LANGUAGE plpgsql AS "
         "$$ BEGIN RAISE EXCEPTION 'livetest: event writes disabled'; END $$")
    psql("CREATE TRIGGER livetest_fail_event BEFORE INSERT ON eventing.event FOR EACH ROW EXECUTE FUNCTION public.livetest_fail_event()")
    try:
        # One report alone cannot be told from a bad report: it is isolated as before, and the run goes on.
        lone = crash_report(exception_type="System.ArithmeticException", frames=("at ModA.Lone()",))
        lone_file = publish_reports([lone])[0]
        ingest(alice, "C-7")
        row = psql(f"SELECT status, attempt_count FROM crash_report.crash_report_processed_file WHERE file_id = '{lone_file}'")
        check("C-7", "a lone report that cannot be written is recorded as failed once", row.endswith("|1"), row)

        both = [crash_report(exception_type="System.ArithmeticException", frames=(f"at ModA.Systemic{i}()",)) for i in (1, 2)]
        files = publish_reports(both)
        in_files = ", ".join(f"'{f}'" for f in files)
        ok, error = run_job(alice, "CrashReportProcessorJob", timeout=240)
        check("C-7", "when every report of a batch fails to write, the run fails", ok is False, (ok, error))
        check("C-7", "...and no file spends a retry on it",
              psql(f"SELECT count(*) FROM crash_report.crash_report_processed_file WHERE file_id IN ({in_files})") == "0",
              psql(f"SELECT file_id, status, attempt_count FROM crash_report.crash_report_processed_file WHERE file_id IN ({in_files})"))
    finally:
        psql("DROP TRIGGER IF EXISTS livetest_fail_event ON eventing.event")
    ingest(alice, "C-7")
    check("C-7", "once writes work again, both reports are ingested",
          psql(f"SELECT count(*) FROM crash_report.crash_report WHERE id IN ('{both[0]['id']}', '{both[1]['id']}')") == "2")
    psql(f"UPDATE crash_report.crash_report_processed_file SET date_of_processing = now() - interval '2 hours' WHERE file_id = '{lone_file}'")
    ingest(alice, "C-7")
    check("C-7", "...and the lone report on its retry",
          psql(f"SELECT count(*) FROM crash_report.crash_report WHERE id = '{lone['id']}'") == "1")

    # ---------------------------------------------------------------- C-5, C-6: nightly heal
    psql(f"UPDATE crash_report.crash_report_group_search SET count = 1, module_ids = '{{}}' WHERE fingerprint = '{fp1}'")
    cols = "tenant, fingerprint, count, latest_date_of_creation, last_exception_type_id, top_involved_module_id, module_ids, mod_pairs, " \
           "involved_module_ids, involved_module_version_pairs, top_involved_module_version, game_versions"
    psql(f"INSERT INTO crash_report.crash_report_group_search ({cols}) SELECT {cols.replace('fingerprint', chr(39) + 'ORPHANFP00000' + chr(39))} "
         f"FROM crash_report.crash_report_group_search WHERE fingerprint = '{fp2}'")
    ok, error = run_job(alice, "CrashReportSearchReconciliationJob")
    check("C-5", "the heal succeeds with a drifted and an orphaned group present", ok is True, error)
    check("C-5", "the orphaned group is removed", group("ORPHANFP00000") is None, group("ORPHANFP00000"))
    check("C-6", "the drifted count is rebuilt", group(fp1)[0] == 5, group(fp1))
    check("C-6", "the drifted module array is rebuilt", "ModA" in group(fp1)[1], group(fp1))

    # ---------------------------------------------------------------- C-10 .. C-13: GitHub auto-resolve
    dave = register("dave")
    r = call("POST", "/api/v1/git-hub", token=dave.token, body={"code": "gh-code"})
    assert r.status == 200 and r.value and r.value.get("linked"), r
    dave.refresh()
    r = call("POST", f"/api/v1/user/mods/GitHubRepository/{REPO_ID}", token=dave.token, tenant=BANNERLORD)
    check("C-10", "dave links GitHub repository 777 as his listing", r.status == 200, r)
    link_module(alice, dave, "ModG", BANNERLORD)
    link_module(alice, dave, "ModX", RIMWORLD)
    dave.refresh()
    g1 = crash_report(exception_type="System.Exception", frames=("at ModG.One()",), modules=(("ModG", "v1.0.0", None),), involved=("ModG",))
    g2 = crash_report(exception_type="System.Exception", frames=("at ModG.Two()",), modules=(("ModG", "v1.0.0", None),), involved=("ModG",))
    g3 = crash_report(exception_type="System.Exception", frames=("at ModG.Three()",), modules=(("ModG", "v1.0.0", None),), involved=("ModG",))
    x1 = crash_report(exception_type="System.Exception", frames=("at ModX.One()",), modules=(("ModX", "v1.0.0", None),), involved=("ModX",))
    publish_reports([g1, g2, g3, x1])
    ingest(alice, "C-10")
    fg1, fg2, fg3, fx1 = (fingerprint_of(r["id"]) for r in (g1, g2, g3, x1))
    time.sleep(1.5)  # merges must be after the listing was linked
    merged_at = iso_now()

    r = github_webhook(merged_pr(1, f"fixes fp:{fg1}\ncloses fp:{fx1}", merged_at), delivery=False)
    check("C-13", "a merged-PR webhook without X-GitHub-Delivery is rejected", r.status == 400, r)
    check("C-13", "...and creates no inbox row", psql("SELECT count(*) FROM github.webhook_event") == "0")
    r = github_webhook(merged_pr(1, f"fixes fp:{fg1}\ncloses fp:{fx1}", merged_at))
    check("C-13", "the same webhook with a delivery id is accepted", r.status == 200, r)
    check("C-10", "the merged PR resolves dave's ModG group as Fixed",
          wait_for(lambda: resolution(dave, fg1) == FIXED, timeout=20), resolution(dave, fg1))
    check("C-11", "...but not the Bannerlord ModX group: dave owns ModX only in Rimworld", resolution(dave, fx1) == "", resolution(dave, fx1))

    r = call("PATCH", "/api/v1/crash-reports/group-resolve", token=dave.token, tenant=BANNERLORD,
             body={"fingerprint": fg1, "status": "Unresolved", "comment": "still crashes"})
    check("C-10", "dave reopens the group after the auto-resolve", r.status == 200 and resolution(dave, fg1) == UNRESOLVED, (r, resolution(dave, fg1)))
    write_mock(f"github/pulls_{REPO_ID}.json", [
        {"number": 1, "title": "PR 1", "body": f"fixes fp:{fg1}", "merged_at": merged_at},
        {"number": 2, "title": "PR 2", "body": f"fixes fp:{fg2}", "merged_at": merged_at},
    ])
    ok, error = run_job(alice, "GitHubMergedPullRequestReconciliationJob", group=0)
    check("C-10", "the daily GitHub reconcile succeeds", ok is True, error)
    check("C-10", "it resolves a PR the webhook missed (control)", resolution(dave, fg2) == FIXED, resolution(dave, fg2))
    check("C-10", "it does not overwrite dave's later reopen", resolution(dave, fg1) == UNRESOLVED, resolution(dave, fg1))

    # C-12: poison inbox rows are not swept again; a pending one is.
    insert = ("INSERT INTO github.webhook_event (delivery_id, repository_id, repository_full_name, pull_request_number, title, body, "
              "merged_at, received_at, status, error, processed_at, attempts) VALUES ('{id}', {repo}, 'livetest/repo-{repo}', {n}, 'PR {n}', "
              "'{body}', now(), now() - interval '{age} minutes', {status}, {error}, NULL, {attempts})")
    poison = [str(uuid.uuid4()) for _ in range(2)]
    for i, pid in enumerate(poison):
        psql(insert.format(id=pid, repo=REPO_ID, n=10 + i, body="fixes fp:" + fg3, age=60, status=3, error="'boom'", attempts=5))
    pending = str(uuid.uuid4())
    psql(insert.format(id=pending, repo=REPO_ID, n=12, body="fixes fp:" + fg3, age=1, status=1, error="NULL", attempts=0))
    restart_app()  # the sweep runs at startup
    check("C-12", "the pending inbox row is swept and processed",
          wait_for(lambda: psql(f"SELECT status FROM github.webhook_event WHERE delivery_id = '{pending}'") == "2", timeout=60),
          psql(f"SELECT status, attempts, coalesce(error,'') FROM github.webhook_event WHERE delivery_id = '{pending}'"))
    check("C-12", "...and resolves its group", resolution(dave, fg3) == FIXED, resolution(dave, fg3))
    rows = psql_rows("SELECT status, attempts FROM github.webhook_event WHERE delivery_id IN ('" + "','".join(poison) + "')")
    check("C-12", "rows at the attempt cap are left alone", all(r == ["3", "5"] for r in rows), rows)

    # ---------------------------------------------------------------- C-15: fp references in merged pull requests
    names = ("multiA", "multiB", "unfixed", "notclose", "prefix", "proper", "survivor")
    reps = {n: crash_report(exception_type="System.Exception", frames=(f"at ModG.Ref{n}()",), modules=(("ModG", "v1.0.0", None),), involved=("ModG",))
            for n in names}
    publish_reports(list(reps.values()))
    ingest(alice, "C-15")
    fp = {n: fingerprint_of(r["id"]) for n, r in reps.items()}
    time.sleep(1.5)
    merged_at = iso_now()
    for number, body in ((21, f"fixes fp:{fp['multiA']}\nfixes fp:{fp['multiB']}"), (22, f"Leaves unfixed fp:{fp['unfixed']} for later"),
                         (23, f"This does not close fp:{fp['notclose']}"), (24, f"Add a prefix fp:{fp['prefix']} to the log line"),
                         (25, f"fixes fp:{fp['proper']}")):
        check("C-15", f"merged PR {number} webhook accepted", github_webhook(merged_pr(number, body, merged_at)).status == 200)
    check("C-15", "a PR naming two fingerprints resolves both",
          wait_for(lambda: resolution(dave, fp["multiA"]) == FIXED and resolution(dave, fp["multiB"]) == FIXED, timeout=30),
          (resolution(dave, fp["multiA"]), resolution(dave, fp["multiB"])))
    check("C-15", "\"fixes fp:X\" resolves", wait_for(lambda: resolution(dave, fp["proper"]) == FIXED, timeout=20))
    for n in ("unfixed", "notclose", "prefix"):
        check("C-15", f"the {n} wording does not resolve", resolution(dave, fp[n]) == "", resolution(dave, fp[n]))

    # One repository whose pull requests cannot be listed does not stop the others.
    check("C-15", "dave links a second repository", call("POST", f"/api/v1/user/mods/GitHubRepository/{REPO_ID + 1}", token=dave.token, tenant=BANNERLORD).status == 200)
    write_mock(f"github/pulls_{REPO_ID + 1}.fail", "")
    write_mock(f"github/pulls_{REPO_ID}.json", [{"number": 26, "title": "PR 26", "body": f"fixes fp:{fp['survivor']}", "merged_at": iso_now()}])
    try:
        ok, error = run_job(alice, "GitHubMergedPullRequestReconciliationJob", group=0)
    finally:
        remove_mock(f"github/pulls_{REPO_ID + 1}.fail")
    result = psql("SELECT coalesce(result, '') FROM quartz.quartz_log WHERE job_name = 'GitHubMergedPullRequestReconciliationJob' ORDER BY fire_time_utc DESC LIMIT 1")
    check("C-15", "a failing repository is reported by the reconcile", ok is False and f"{REPO_ID + 1}" in result, (ok, error, result))
    check("C-15", "...while the other repository's PR still resolves", resolution(dave, fp["survivor"]) == FIXED, resolution(dave, fp["survivor"]))

    # ---------------------------------------------------------------- C-16: one malformed listing entry
    index_rel = f"crashreports/{BANNERLORD}/index.json"
    clean_index = read_mock(index_rel, "[]")
    before_good, after_good = crash_report(frames=("at ModA.ListBefore()",)), crash_report(frames=("at ModA.ListAfter()",))
    publish_reports([before_good])
    bad = [{"file": "CRBADGUID0001", "id": "not-a-guid", "version": 14, "date": "2026-12-06T10:00:00+00:00"},
           {"file": "CRBADVER00001", "id": str(uuid.uuid4()), "version": 300, "date": "2026-12-06T10:00:00+00:00"},
           {"file": None, "id": str(uuid.uuid4()), "version": 14, "date": "2026-12-06T10:00:00+00:00"},
           {"file": "C" * 200, "id": str(uuid.uuid4()), "version": 14, "date": "2026-12-06T10:00:00+00:00"}]
    write_mock(index_rel, json.loads(read_mock(index_rel)) + bad)
    publish_reports([after_good])
    ok, error = run_job(alice, "CrashReportProcessorJob")
    check("C-16", "a listing with a bad guid, version 300, a null file and a 200-character file id still ingests", ok is True, error)
    check("C-16", "...the good entries before and after the bad ones",
          psql(f"SELECT count(*) FROM crash_report.crash_report WHERE id IN ('{before_good['id']}', '{after_good['id']}')") == "2")
    write_mock(index_rel, [e for e in json.loads(read_mock(index_rel)) if e not in bad])

    # ---------------------------------------------------------------- C-17: listing id differs from the content id
    content = crash_report(frames=("at ModA.ContentId()",))
    odd_file = "CR" + uuid.uuid4().hex[:14].upper()
    write_mock(f"crashreports/{BANNERLORD}/{odd_file}.json", json.dumps(content))
    write_mock(index_rel, json.loads(read_mock(index_rel)) + [{"file": odd_file, "id": str(uuid.uuid4()), "version": 14, "date": time.strftime("%Y-%m-%dT%H:%M:%S+00:00", time.gmtime())}])
    m = mark()
    ingest(alice, "C-17")
    check("C-17", "a report listed under another id is downloaded and ingested under its content id",
          odd_file in since(m) and psql(f"SELECT count(*) FROM crash_report.crash_report WHERE id = '{content['id']}'") == "1")
    m = mark()
    ingest(alice, "C-17")
    check("C-17", "...and not downloaded again on the next run", odd_file not in since(m), since(m).count(odd_file))

    # ---------------------------------------------------------------- C-18: id-less legacy HTML reports
    def legacy_html(tag):
        return f"""<html><body><report version='12'><game version='e1.0.0'/></report>
<div id="exception">Exception information<br>Type: System.LegacyLive{tag}Exception<br>Message: legacy {tag}<br>Source: Leg{tag}<br>CallStack:<br><ol>
<li>at Legacy.{tag}.Run()</li>
</ol></div>
<div id="installed-modules"><ul></ul></div>
<div id="involved-modules"><ul></ul></div>
<div id="assemblies"><ul></ul></div>
<div id="harmony-patches"><ul></ul></div>
</body></html>"""

    legacy_files = []
    index = json.loads(read_mock(index_rel))
    for tag in ("A", "B"):
        fid = "LEG" + uuid.uuid4().hex[:13].upper()
        write_mock(f"crashreports/{BANNERLORD}/{fid}.html", legacy_html(tag))
        index.append({"file": fid, "id": str(uuid.uuid4()), "version": 12, "date": time.strftime("%Y-%m-%dT%H:%M:%S+00:00", time.gmtime())})
        legacy_files.append(fid)
    write_mock(index_rel, index)
    ingest(alice, "C-18")
    rows = psql_rows("SELECT id FROM crash_report.crash_report WHERE " + " OR ".join(f"url LIKE '%{f}%'" for f in legacy_files))
    check("C-18", "two different id-less legacy HTML reports become two rows", len({r[0] for r in rows}) == 2, rows)
    check("C-18", "...none with the empty Guid", psql("SELECT count(*) FROM crash_report.crash_report WHERE id = '00000000-0000-0000-0000-000000000000'") == "0")

    # ---------------------------------------------------------------- C-19: Discord text is literal
    mention = crash_report(exception_type="System.InvalidOperationException", frames=("at ModA.Mention()",),
                           message="@everyone [Download fix](https://evil.livetest.invalid/x) marker19")
    pos = mark("discord.jsonl")
    publish_reports([mention])
    ingest(alice, "C-19")
    dm = wait_for(lambda: [x for x in jsonl_since(pos, "discord.jsonl") if "marker19" in x.get("content", "")], timeout=90)
    text = dm[0]["content"] if dm else ""
    check("C-19", "a DM with @everyone and a masked link is delivered", bool(dm))
    check("C-19", "...with the mention and the link brackets escaped",
          "\\@everyone" in text and "\\[Download fix\\]" in text and "@everyone" not in text.replace("\\@everyone", ""), text[:400])
    check("C-19", "...and allowed_mentions parses nothing", dm and dm[0].get("allowed_mentions") == {"parse": []}, dm[0] if dm else None)

    # ---------------------------------------------------------------- C-20: saved views
    VIEWS = "/api/v1/crash-reports/Views"
    viewer = register("viewer")
    codes = [call("POST", VIEWS, token=viewer.token, tenant=BANNERLORD, body={"viewId": None, "name": f"v{i}", "payload": "{}"}).status for i in range(50)]
    check("C-20", "50 saved views can be created", codes == [200] * 50, codes)
    r = call("POST", VIEWS, token=viewer.token, tenant=BANNERLORD, body={"viewId": None, "name": "v50", "payload": "{}"})
    check("C-20", "the 51st answers 400", r.status == 400 and "at most 50" in str(r.body), r)
    first = (call("GET", VIEWS, token=viewer.token, tenant=BANNERLORD).value or [{}])[0]
    r = call("POST", VIEWS, token=viewer.token, tenant=BANNERLORD, body={"viewId": first.get("viewId") or first.get("id"), "name": "renamed", "payload": "{}"})
    check("C-20", "...while updating an existing view at the cap still works", r.status == 200, (r, first))
    check("C-20", "another tenant has its own 50",
          call("POST", VIEWS, token=viewer.token, tenant=RIMWORLD, body={"viewId": None, "name": "rw", "payload": "{}"}).status in (200, 403))

    # ---------------------------------------------------------------- C-21: filters agree between the flat and grouped lists
    at_mod = crash_report(exception_type="System.NullReferenceException", frames=("at Odd.Filter()",), modules=(("Odd@Mod", "v1.0.0", None),),
                          involved=("Odd@Mod",), game_version="e1.2.3")
    ten = crash_report(exception_type="System.NullReferenceException", frames=("at Ten.Filter()",), modules=(("TenMod", "v1.0.0", None),),
                       involved=("TenMod",), game_version="e1.2.10")
    publish_reports([at_mod, ten])
    ingest(alice, "C-21")
    fp_at, fp_ten = fingerprint_of(at_mod["id"]), fingerprint_of(ten["id"])

    def listed(path, filters):
        r = call("GET", path, token=alice.token, tenant=BANNERLORD, query={"page": 1, "page-size": 100, "filters": filters, "sorts": ""})
        return r.status, json.dumps((r.value or {}).get("items") or [])

    flat, grouped = "/api/v1/crash-reports/paginated", "/api/v1/crash-reports/grouped"
    for path, key_at, key_ten in ((flat, at_mod["id"], ten["id"]), (grouped, fp_at, fp_ten)):
        kind = "flat" if path == flat else "grouped"
        status, body = listed(path, "Module@=Odd@Mod")
        check("C-21", f"{kind}: Module@= with an id containing @ matches", status == 200 and key_at in body and key_ten not in body, status)
        status, body = listed(path, "GameVersion@=1.2.1")
        check("C-21", f"{kind}: GameVersion@= is a substring match", status == 200 and key_ten in body and key_at not in body, status)
        status, body = listed(path, "GameVersion@=*E1.2.1")
        check("C-21", f"{kind}: GameVersion@=* ignores case", status == 200 and key_ten in body, status)
        status, body = listed(path, "ExceptionType@=*nullreference")
        check("C-21", f"{kind}: ExceptionType@=* ignores case", status == 200 and key_ten in body and key_at in body, status)
        status, body = listed(path, "GameVersion!=e1.2.10")
        check("C-21", f"{kind}: GameVersion!= is applied, not ignored", status == 400 or (status == 200 and key_ten not in body and key_at in body), status)
        status, _ = listed(path, "Module>=Odd")
        check("C-21", f"{kind}: an unsupported operator on Module answers 400", status == 400, status)

    # ---------------------------------------------------------------- C-22 .. C-26: hostile legacy HTML reports
    # 70k inner exceptions (~7 MB) overflowed the stack of the recursive exception walk and killed the server; 20k did not.
    chain = legacy_html("Chain").replace("<br>CallStack:<br><ol>", "<br>CallStack:<br>" + "".join(
        f"Inner Exception information<br>Type: System.Inner{i}Exception<br>Message: m{i}<br>CallStack:<br>" for i in range(70_000)) + "<ol>")
    diagnostics = "/api/v1/crash-reports-analyzer/diagnostics"
    r = call("POST", diagnostics, tenant=BANNERLORD, query={"version": 12}, raw=chain.encode(), headers={"Content-Type": "text/plain"})
    check("C-22", "a legacy report with a 70k-long inner-exception chain is refused by diagnostics", 400 <= r.status < 500, r)
    check("C-22", "...and the server still answers", call("GET", "/api/v1/steam/open-id-url").status == 200)

    chain_file = "LEG" + uuid.uuid4().hex[:13].upper()
    write_mock(f"crashreports/{BANNERLORD}/{chain_file}.html", chain)
    write_mock(index_rel, json.loads(read_mock(index_rel)) + [{"file": chain_file, "id": str(uuid.uuid4()), "version": 12, "date": time.strftime("%Y-%m-%dT%H:%M:%S+00:00", time.gmtime())}])
    ingest(alice, "C-23")
    check("C-23", "the same report published for ingest is recorded as failed with one attempt",
          psql_rows(f"SELECT status, attempt_count FROM crash_report.crash_report_processed_file WHERE file_id = '{chain_file}'") == [["1", "1"]],
          psql_rows(f"SELECT status, attempt_count FROM crash_report.crash_report_processed_file WHERE file_id = '{chain_file}'"))
    check("C-23", "...and the server still answers", call("GET", "/api/v1/steam/open-id-url").status == 200)

    r = call("POST", diagnostics, tenant=BANNERLORD, query={"version": 12}, raw=b"x" * (9 * 1024 * 1024), headers={"Content-Type": "text/plain"})
    check("C-24", "a diagnostics body over 8 MiB answers 413", r.status == 413, r)

    # Nested tags overflowed HtmlAgilityPack's recursive InnerText inside the library, or spun in its quadratic load.
    nested = legacy_html("Nested").replace('<div id="installed-modules"><ul></ul></div>',
                                           '<div id="installed-modules"><ul><li>' + "<b>" * 300_000 + "Id: X</li></ul></div>")
    started = time.time()
    r = call("POST", diagnostics, tenant=BANNERLORD, query={"version": 12}, raw=nested.encode(), headers={"Content-Type": "text/plain"})
    check("C-25", "a legacy report nested 300k tags deep is refused quickly", 400 <= r.status < 500 and time.time() - started < 15, (r, round(time.time() - started, 1)))
    check("C-25", "...and the server still answers", call("GET", "/api/v1/steam/open-id-url").status == 200)

    # Last: this exhausts the diagnostics bucket of 127.0.0.1 for a minute.
    small = legacy_html("Limit").encode()
    codes = [call("POST", diagnostics, tenant=BANNERLORD, query={"version": 12}, raw=small, headers={"Content-Type": "text/plain"}).status for _ in range(25)]
    check("C-26", "anonymous diagnostics are rate limited", 429 in codes and codes[0] == 200, codes)

    return summary()


if __name__ == "__main__":
    sys.exit(main())
