"""Server side of the frontend findings (review section 7, F-1 .. F-11), plus the fixture the browser checks use.

Runs against a freshly reset stack and leaves it seeded for a browser session (see SKILL.md, Browser checks):
  fe-admin   super administrator, sign in with key-fe-admin; 31 manual user-to-module links exist
  fe-user    ordinary user, sign in with key-fe-user; sees 30 Bannerlord crash reports through ModA,
             3 of them with exception type Livetest.RareException
"""
from livetest import *

STEAM_SIGNIN = "/api/v1/steam/authenticate-via-open-id"
STEAM_REGISTER = "/api/v1/steam/register-via-open-id"


def registration_ticket(r):
    error = r.body.get("error") if isinstance(r.body, dict) else None
    return (error or {}).get("registrationTicket")


def main():
    wait_up()
    reset_stack()

    # ---------------------------------------------------------------- F-1: first-time Steam sign-in
    steam_id = "76561198000000777"
    assertion = steam_assertion(steam_id)
    r = call("POST", STEAM_SIGNIN, body={"queries": assertion})
    ticket = registration_ticket(r)
    check("F-1", "sign-in of an unknown Steam identity answers 404 with a registration ticket", r.status == 404 and bool(ticket), r)

    r = call("POST", STEAM_REGISTER, body={"queries": assertion, "email": "steam@livetest.invalid"})
    check("F-1", "the fake now behaves like Steam: the same assertion cannot be verified twice", r.status == 400, r)

    r = call("POST", STEAM_REGISTER, body={"queries": assertion, "email": "steam@livetest.invalid", "registrationTicket": ticket})
    check("F-1", "registration redeems the ticket instead of re-checking the spent assertion", r.status == 200 and r.value and r.value.get("token"), r)
    steam_token = r.value["token"] if r.status == 200 else None
    rows = psql_rows(f"SELECT count(*) FROM \"user\".integration WHERE integration_id = '{steam_id}'") if steam_token else [["0"]]
    check("F-1", "the Steam identity is linked to the new account", rows and rows[0][0] == "1", rows)

    r = call("POST", STEAM_REGISTER, body={"queries": steam_assertion("76561198000000778"), "registrationTicket": ticket})
    check("F-1", "a ticket works once", r.status == 400, r)
    r = call("POST", STEAM_REGISTER, body={"queries": steam_assertion("76561198000000779"), "registrationTicket": "forged"})
    check("F-1", "an unknown ticket is refused", r.status == 400, r)

    r = call("POST", STEAM_SIGNIN, body={"queries": steam_assertion(steam_id)})
    check("F-1", "the registered Steam user signs in with a fresh assertion", r.status == 200 and r.value and r.value.get("token"), r)
    check("F-1", "a sign-in that finds the account issues no ticket", registration_ticket(r) is None, r)

    r = call("POST", STEAM_REGISTER, body={"queries": steam_assertion("76561198000000780"), "email": "direct@livetest.invalid"})
    check("F-1", "registering with an unused assertion and no ticket still works", r.status == 200, r)

    # ---------------------------------------------------------------- F-11: the browser can read the refresh header
    user = register("fe-user")
    stale = user.token
    psql(f"UPDATE \"user\".\"user\" SET metadata_version = metadata_version + 1 WHERE id = '{user.id}'")
    restart_app()
    r = call("GET", "/api/v1/app-user/profile", token=stale, headers={"Origin": "http://localhost:5173"})
    check("F-11", "a stale token gets a re-minted one", bool(r.refreshed_token), r)
    check("F-11", "...exposed to the browser through CORS", "authentication-refresh" in r.headers.get("access-control-expose-headers", "").lower(), r.headers)
    user.refresh()

    # ---------------------------------------------------------------- fixture for the browser checks
    admin = make_super_admin(register("fe-admin"))
    user.refresh()
    link_module(admin, user, "ModA")
    for i in range(30):
        link_module(admin, admin, f"Livetest.Module{i:02}")
    r = call("GET", "/api/v1/link-manager/paginated", token=admin.token, tenant=BANNERLORD, query={"page": 2, "page-size": 25})
    meta = (r.value or {}).get("metadata") or {}
    # 31 links: fe-user's ModA link and fe-admin's 30.
    check("F-8", "the link manager pages server-side (page 2 of 31 links at 25 per page)",
          r.status == 200 and len(r.value["items"]) == 6 and int(meta.get("totalCount", 0)) == 31, (meta, len((r.value or {}).get("items", []))))

    reports = [crash_report(exception_type="System.NullReferenceException", frames=(f"at Mod.A.Do{i}()",), modules=(("ModA", "v1.0.0", None),))
               for i in range(27)]
    reports += [crash_report(exception_type="Livetest.RareException", frames=(f"at Mod.A.Rare{i}()",), modules=(("ModA", "v1.0.0", None),))
                for i in range(3)]
    publish_reports(reports)
    ok, error = run_job(admin, "CrashReportProcessorJob")
    check("fixture", "30 crash reports ingested", ok is True and psql("SELECT count(*) FROM crash_report.crash_report") == "30", error)

    return summary()


if __name__ == "__main__":
    sys.exit(main())
