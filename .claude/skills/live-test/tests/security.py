"""Authentication, authorization and identity-linking checks (review section 3, S-1 .. S-17; second bug hunt, S-18 .. S-28).

Runs against a freshly reset stack. Steam, Nexus Mods, Discord and GOG are faked by mocks/mocks.py.
"""
import random
import re
import threading
import urllib.parse
import uuid
from concurrent.futures import ThreadPoolExecutor

from livetest import *


def profile_status(token):
    return call("GET", "/api/v1/app-user/profile", token=token).status


def burst(n, fn):
    """n calls of fn released together."""
    barrier = threading.Barrier(n)

    def go(_):
        barrier.wait()
        return fn()

    with ThreadPoolExecutor(n) as ex:
        return list(ex.map(go, range(n)))


def bug_hunt_checks(alice):
    """S-18 .. S-27: the second bug hunt. Restarts first so the registrations below have a fresh anonymous bucket."""
    restart_app()
    alice.refresh()
    U = '"user"."user"'
    P = "/api/v1/user/notifications/preferences"
    G = "/api/v1/role-manager/grants"
    HOOKS = "/api/v1/webhook-subscriptions"

    # ---------------------------------------------------------------- S-18: ambiguous credentials
    eve = register("eve")
    create_api_key(eve)
    r = call("GET", "/api/v1/app-user/profile", token=eve.token, apikey=eve.api_key)
    check("S-18", "a bearer token together with an X-Api-Key is refused as ambiguous", r.status == 400, r)
    r = call("GET", G, token=alice.token, apikey=alice.api_key, tenant=BANNERLORD)
    check("S-18", "...also on a staff endpoint, even with the caller's own key", r.status == 400, r)
    check("S-18", "either credential alone still works",
          call("GET", "/api/v1/app-user/profile", token=eve.token).status == 200 and call("GET", "/api/v1/user/integrations", apikey=eve.api_key).status == 200)

    # ---------------------------------------------------------------- S-19: usernames
    def rename(user, name):
        r = call("POST", "/api/v1/app-user/update-profile", token=user.token, body={"username": name})
        user.token = r.refreshed_token or user.token
        return r

    check("S-19", "a 65-character username is refused", rename(eve, "e" * 65).status == 400)
    check("S-19", "a username with a right-to-left override is refused", rename(eve, "eve‮gnp").status == 400)
    check("S-19", "a username with NUL is refused (was a 500)", rename(eve, "eve\u0000x").status == 400)
    r = rename(eve, "e" * 64)
    check("S-19", "a 64-character username is accepted", r.status == 200, r)
    psql(f"UPDATE {U} SET username = '{'o' * 300}', metadata_version = metadata_version + 1 WHERE id = '{eve.id}'")
    restart_app()
    r = call("POST", "/api/v1/nexus-mods/authenticate-via-api-key", body={"apiKey": eve.key})
    check("S-19", "an account with a pre-existing 300-character username still signs in", r.status == 200, r)
    if r.status == 200:
        eve.token = r.value["token"]
    r = rename(eve, "eve")
    check("S-19", "...and can rename itself to a valid name", r.status == 200 and call("GET", "/api/v1/app-user/profile", token=eve.token).value["name"] == "eve", r)

    # ---------------------------------------------------------------- S-20: registration races and unreadable connections
    restart_app()  # the bursts below need most of the anonymous bucket
    name = "racer" + uuid.uuid4().hex[:6]
    rs = burst(10, lambda: call("POST", "/api/v1/nexus-mods/register-via-api-key", body={"apiKey": f"key-{name}", "email": None}))
    codes = sorted(r.status for r in rs)
    check("S-20", "10 parallel registrations with one new Nexus Mods key: one 200, nine 400", codes == [200] + [400] * 9, codes)
    check("S-20", "...the losers are told the account already exists",
          all("already exists" in str(r.body) for r in rs if r.status == 400), [r for r in rs if r.status == 400][:1])
    check("S-20", "...and exactly one user row owns the identity",
          psql(f"SELECT count(*) FROM {U} u JOIN \"user\".integration i ON i.user_id = u.id WHERE i.integration_type = 1 AND i.integration_id = '{nexus_user_id(name)}'") == "1"
          and psql(f"SELECT count(*) FROM {U} WHERE username = '{name}'") == "1")
    winner = next((r.value["token"] for r in rs if r.status == 200), None)
    check("S-20", "the winner's Nexus Mods user-info answers", winner and call("GET", "/api/v1/nexus-mods/user-info", token=winner).status == 200)

    steam_id = str(76561198200000000 + random.randint(0, 99999))
    rs = burst(10, lambda: call("POST", "/api/v1/steam/register-via-open-id",
                                body={"queries": steam_assertion(steam_id), "email": f"s{uuid.uuid4().hex[:8]}@livetest.invalid"}))
    codes = sorted(r.status for r in rs)
    check("S-20", "10 parallel Steam registrations of one new Steam id: one 200, nine 400", codes == [200] + [400] * 9, codes)
    check("S-20", "...and one integration row",
          psql(f"SELECT count(*) FROM \"user\".integration WHERE integration_type = 4 AND integration_id = '{steam_id}'") == "1")
    steam_winner = next((r.value["token"] for r in rs if r.status == 200), None)
    check("S-20", "the Steam winner's user-info answers", steam_winner and call("GET", "/api/v1/steam/user-info", token=steam_winner).status == 200)

    psql(f"UPDATE \"user\".integration SET configuration_enc = decode('00ff00ff', 'hex') WHERE integration_type = 1 AND integration_id = '{nexus_user_id(name)}'")
    r = call("GET", "/api/v1/nexus-mods/user-info", token=winner)
    check("S-20", "an unreadable stored Nexus Mods connection answers 400 asking to sign in again",
          r.status == 400 and "Sign in with Nexus Mods again" in str(r.body), r)
    r = call("POST", "/api/v1/nexus-mods/authenticate-via-api-key", body={"apiKey": f"key-{name}"})
    healed = r.status == 200 and call("GET", "/api/v1/nexus-mods/user-info", token=r.value["token"]).status == 200
    check("S-20", "...and signing in again heals it", healed, r)

    # ---------------------------------------------------------------- S-21: confirmation mail throttle
    restart_app()
    frank = register("frank" + uuid.uuid4().hex[:6])
    check("S-21", "registering with an email sends one confirmation", len(mail_to(f"{frank.name}@livetest.invalid")) == 1)
    r = call("POST", "/api/v1/app-user/resend-email-confirmation", token=frank.token)
    check("S-21", "a resend within 60 s answers 429 with Retry-After",
          r.status == 429 and int(r.headers.get("retry-after") or 0) > 0, (r, r.headers.get("retry-after")))
    check("S-21", "...and says why", "Try again in" in str(r.body), r)
    second, third = (f"frank-{uuid.uuid4().hex[:8]}@livetest.invalid" for _ in range(2))
    codes = []
    for i in range(6):
        r = call("POST", "/api/v1/app-user/update-profile", token=frank.token, body={"email": second if i % 2 == 0 else third})
        frank.token = r.refreshed_token or frank.token
        codes.append(r.status)
    check("S-21", "alternating email changes within a minute are throttled", 429 in codes and all(c in (200, 429) for c in codes), codes)
    time.sleep(5)
    sent = len(mail_to(second, timeout=8)) + len(mail_to(third, timeout=8))
    check("S-21", "...and send no confirmation mail past the throttle", sent == 0, sent)

    # ---------------------------------------------------------------- S-22: API key and webhook caps, other users' objects
    gina = register("gina")
    created = [call("POST", "/api/v1/user/api-keys", token=gina.token, body={"name": f"k{i}"}) for i in range(25)]
    check("S-22", "25 API keys can be created", all(r.status == 200 for r in created), [r.status for r in created])
    r = call("POST", "/api/v1/user/api-keys", token=gina.token, body={"name": "k25"})
    check("S-22", "the 26th API key is refused with 400", r.status == 400 and "at most 25" in str(r.body), r)
    r = call("POST", "/api/v1/user/api-keys", token=eve.token, body={"name": "a\u0000b"})
    check("S-22", "an API key name with NUL is refused (was a 500)", r.status == 400, r)
    gina_key = created[0].value["id"]
    r = call("DELETE", f"/api/v1/user/api-keys/{gina_key}", token=eve.token)
    check("S-22", "deleting another user's API key answers 404", r.status == 404, r)
    check("S-22", "...and leaves it in place", any(k["id"] == gina_key for k in call("GET", "/api/v1/user/api-keys", token=gina.token).value))
    check("S-22", "deleting one's own key works", call("DELETE", f"/api/v1/user/api-keys/{gina_key}", token=gina.token).status == 200)
    check("S-22", "deleting a key that does not exist answers 404", call("DELETE", f"/api/v1/user/api-keys/{uuid.uuid4()}", token=gina.token).status == 404)

    def hook(user, i, url=None, name=None):
        return call("POST", HOOKS, token=user.token, tenant=BANNERLORD,
                    body={"name": name or f"h{i}", "url": url or f"http://hooks.livetest.invalid/gina-{i}", "eventTypes": None, "secret": None})

    subs = [hook(gina, i) for i in range(25)]
    check("S-22", "25 webhook subscriptions can be created on one tenant", all(r.status == 200 for r in subs), [r.status for r in subs])
    r = hook(gina, 25)
    check("S-22", "the 26th answers 400", r.status == 400 and "at most 25" in str(r.body), r)
    check("S-22", "...while another tenant still has room", call("POST", HOOKS, token=gina.token, tenant=RIMWORLD, body={
        "name": "other", "url": "http://hooks.livetest.invalid/gina-rw", "eventTypes": None, "secret": None}).status in (200, 403))
    check("S-22", "a webhook URL with credentials is refused", hook(eve, 0, url="http://user:pass@hooks.livetest.invalid/x").status == 400)
    check("S-22", "a webhook name with NUL is refused (was a 500)", hook(eve, 0, name="a\u0000b").status == 400)
    sub_id = next(s["subscriptionId"] for s in call("GET", HOOKS, token=gina.token, tenant=BANNERLORD).value)
    r = call("PUT", f"{HOOKS}/{sub_id}", token=eve.token, tenant=BANNERLORD,
             body={"name": "x", "url": "http://hooks.livetest.invalid/x", "enabled": True, "eventTypes": None})
    check("S-22", "updating another user's webhook answers 404", r.status == 404, r)
    check("S-22", "deleting another user's webhook answers 404", call("DELETE", f"{HOOKS}/{sub_id}", token=eve.token, tenant=BANNERLORD).status == 404)
    check("S-22", "reading another user's webhook deliveries answers 404",
          call("GET", f"{HOOKS}/{sub_id}/deliveries", token=eve.token, tenant=BANNERLORD).status == 404)
    check("S-22", "...and the webhook is untouched",
          any(s["subscriptionId"] == sub_id and s["name"] == "h0" for s in call("GET", HOOKS, token=gina.token, tenant=BANNERLORD).value))
    check("S-22", "the owner deletes it", call("DELETE", f"{HOOKS}/{sub_id}", token=gina.token, tenant=BANNERLORD).status == 200)
    check("S-22", "...and deleting it again answers 404", call("DELETE", f"{HOOKS}/{sub_id}", token=gina.token, tenant=BANNERLORD).status == 404)

    # ---------------------------------------------------------------- S-23: grant rules
    hank, ivy, jack = register("hank"), register("ivy"), register("jack")
    for u in (hank, ivy):
        check("S-23", f"a super admin grants {u.name} Administrator", call("POST", G, token=alice.token, tenant=BANNERLORD,
              body={"userId": u.id, "role": "administrator", "integration": "NexusMods"}).status == 200)
    hank.refresh()
    r = call("POST", G, token=hank.token, tenant=BANNERLORD, body={"userId": jack.id, "role": "MODERATOR", "integration": "NexusMods"})
    check("S-23", "a tenant admin grants Moderator (role names are case-insensitive)", r.status == 200, r)
    r = call("POST", G, token=hank.token, tenant=BANNERLORD, body={"userId": jack.id, "role": "administrator", "integration": "NexusMods"})
    check("S-23", "a tenant admin cannot grant Administrator (403 with the reason)", r.status == 403 and "below your own" in str(r.body), r)
    r = call("DELETE", G, token=hank.token, tenant=BANNERLORD, body={"userId": ivy.id, "integration": "NexusMods", "role": None})
    check("S-23", "a tenant admin cannot revoke a peer admin", r.status == 403 and "below your own" in str(r.body), r)
    r = call("DELETE", G, token=hank.token, tenant=BANNERLORD, body={"userId": jack.id, "integration": "NexusMods", "role": "moderator"})
    check("S-23", "...but revokes the moderator", r.status == 200, r)
    r = call("DELETE", G, token=alice.token, tenant=BANNERLORD, body={})
    check("S-23", "an empty revoke body answers 400 naming the field (was a 500)", r.status == 400 and "userId" in str(r.body).replace("UserId", "userId"), r)
    r = call("GET", "/api/v1/role-manager/directory", token=alice.token, tenant=BANNERLORD, query={"search": "hank", "scope": "None"})
    check("S-23", "the role manager directory finds a user by username and shows the name",
          r.status == 200 and any(u.get("name") == "hank" for u in r.value or []), r)

    # ---------------------------------------------------------------- S-24: merges carry API keys and webhooks
    kate_steam = str(76561198300000000 + random.randint(0, 99999))
    r = call("POST", "/api/v1/steam/register-via-open-id", body={"queries": steam_assertion(kate_steam), "email": f"kate-{kate_steam[-5:]}@livetest.invalid"})
    kate_token = r.value["token"] if r.status == 200 else None
    kate_key = call("POST", "/api/v1/user/api-keys", token=kate_token, body={"name": "kate"}).value["key"]
    hook_r = call("POST", HOOKS, token=kate_token, tenant=BANNERLORD, body={"name": "kate", "url": "http://hooks.livetest.invalid/kate", "eventTypes": None, "secret": None})
    check("S-24", "a Steam-only account with an API key and a webhook", r.status == 200 and hook_r.status == 200, (r, hook_r))
    leo = register("leo")
    r = call("POST", "/api/v1/steam/add-link", token=leo.token, body={"queries": steam_assertion(kate_steam, steam_link_return_to(leo))})
    conflict = (r.value or {}).get("conflict") or {}
    check("S-24", "the merge preview counts the key and the webhook",
          str(conflict.get("apiKeyCount")) == "1" and str(conflict.get("webhookSubscriptionCount")) == "1", conflict)
    r = call("POST", "/api/v1/user/integrations/merge", token=leo.token, body={"ticket": conflict.get("mergeTicket")})
    check("S-24", "the merge succeeds", r.status == 200, r)
    leo.refresh()
    r = call("GET", "/api/v1/app-user/profile", apikey=kate_key)
    check("S-24", "the merged-away account's API key authenticates as the survivor", r.status == 200 and r.value["userId"] == leo.id, r)
    check("S-24", "...and its webhook is listed on the survivor",
          any(s["name"] == "kate" for s in call("GET", HOOKS, token=leo.token, tenant=BANNERLORD).value or []))

    # ---------------------------------------------------------------- S-25: former 500s answer 4xx
    r = call("PATCH", "/api/v1/crash-reports", token=alice.token, tenant=BANNERLORD, body={})
    check("S-25", "PATCH /crash-reports with {} answers 400 naming the field", r.status == 400 and "rashReportId" in str(r.body), r)
    check("S-25", "POST /user/mods/None/1 answers 400", call("POST", "/api/v1/user/mods/None/1", token=eve.token, tenant=BANNERLORD).status == 400)
    r = call("POST", "/api/v1/mod-to-module", token=alice.token, tenant=BANNERLORD, body={"provider": -1, "providerModId": "1", "moduleId": "Some.Mod"})
    check("S-25", "mod-to-module with provider -1 answers 400", r.status == 400, r)
    shared = "discord-shared-" + uuid.uuid4().hex[:6]
    check("S-25", "gina links a Discord account", call("POST", "/api/v1/discord", token=gina.token, body={"code": shared}).status == 200)
    r = call("POST", "/api/v1/discord", token=hank.token, body={"code": shared})
    check("S-25", "linking the same Discord account to a second user answers 409", r.status == 409, r)
    for path, q in (("/api/v1/crash-reports/paginated", {"sorts": "ModuleIdToVersion"}), ("/api/v1/crash-reports/grouped", {"filters": "Total>0"})):
        r = call("GET", path, token=alice.token, tenant=BANNERLORD, query={"page": 1, "page-size": 5, "filters": "", "sorts": "", **q})
        check("S-25", f"{path} with {q} answers 200", r.status == 200, r)
    r = call("PATCH", "/api/v1/crash-reports/group-resolve", token=alice.token, tenant=BANNERLORD, body={"fingerprint": "A" * 3000, "status": "Fixed", "comment": None})
    check("S-25", "group-resolve with a 3000-character fingerprint answers 400", r.status == 400, r)
    r = call("PATCH", "/api/v1/crash-reports/group-resolve", token=alice.token, tenant=BANNERLORD, body={"fingerprint": "AAAAAAAAAAAAA", "status": "Fixed", "comment": "x" * (2 * 1024 * 1024)})
    check("S-25", "group-resolve with a 2 MB comment answers 400", r.status == 400, r)
    r = call("PATCH", "/api/v1/crash-reports/group-resolve", token=alice.token, tenant=BANNERLORD, body={"fingerprint": "AAAAAAAAAAAAA", "status": "Fixed", "comment": None})
    check("S-25", "group-resolve of an unknown fingerprint answers 404", r.status == 404, r)
    write_mock("steam/details/7700002.json", {"response": {"result": 1, "resultcount": 1, "publishedfiledetails": [
        {"publishedfileid": "7700002", "result": 1, "creator": steam_id, "consumer_app_id": 261550, "title": "T" * 600}]}})
    r = call("POST", "/api/v1/user/mods/SteamWorkshopItem/7700002", token=steam_winner, tenant=BANNERLORD)
    stored = psql("SELECT max(length(name)) FROM mod.mod_listing WHERE provider_mod_id = '7700002'")
    check("S-25", "a Steam item with a 600-character title is added, the name truncated", r.status == 200 and stored and 0 < int(stored) < 600, (r, stored))

    # ---------------------------------------------------------------- S-26: Discord webhook preferences persist
    body = {"preferences": [{"type": "NewCrashReport", "email": True, "discord": True}], "discordMode": "Webhook",
            "discordWebhookUrl": "https://discord.com/api/webhooks/1/livetest"}
    r = call("PUT", P, token=gina.token, body=body)
    v = call("GET", P, token=gina.token).value or {}
    check("S-26", "preferences with a non-empty list and Webhook mode persist the mode and URL",
          r.status == 200 and v.get("discordMode") == "Webhook" and v.get("discordWebhookUrl") == body["discordWebhookUrl"], (r, v))
    r = call("PUT", P, token=gina.token, body={**body, "discordMode": "DirectMessage", "discordWebhookUrl": None})
    v = call("GET", P, token=gina.token).value or {}
    check("S-26", "...and switching back to DirectMessage persists too", r.status == 200 and v.get("discordMode") == "DirectMessage", (r, v))

    # ---------------------------------------------------------------- S-27: the reports proxy is sandboxed
    fid = "SEC" + uuid.uuid4().hex[:13].upper()
    write_mock(f"crashreports/{BANNERLORD}/{fid}.html", "<html><body>sandboxed</body></html>")
    r = call("GET", f"/api/v1/reports/{fid}.html", query={"tenant": BANNERLORD})
    csp = r.headers.get("content-security-policy", "")
    check("S-27", "a proxied report carries a CSP sandbox", r.status == 200 and "sandbox" in csp, (r.status, r.headers))
    check("S-27", "...and nosniff", r.headers.get("x-content-type-options") == "nosniff", r.headers)
    check("S-27", "a junk tenant answers 400", call("GET", f"/api/v1/reports/{fid}.html", query={"tenant": "abc"}).status == 400)
    return eve


def main():
    wait_up()
    reset_stack()

    alice, bob = register("alice"), register("bob")
    bob_t0 = bob.token
    # Promoted in the database before alice's first authenticated request, so her token is stale but not cached.
    psql(f"UPDATE \"user\".\"user\" SET is_super_admin = true, metadata_version = metadata_version + 1 WHERE id = '{alice.id}'")

    # ---------------------------------------------------------------- S-3, S-12: claims follow the database
    r = call("GET", "/api/v1/role-manager/grants", token=alice.token, tenant=BANNERLORD)
    check("S-3", "a stale token of a newly promoted super admin is refreshed within the request", r.status == 200 and r.refreshed_token, r)
    alice.token = r.refreshed_token or alice.token

    r = call("POST", "/api/v1/role-manager/grants", token=alice.token, tenant=BANNERLORD, body={"userId": bob.id, "role": "administrator", "integration": "NexusMods"})
    check("S-3", "alice grants bob administrator on Bannerlord", r.status == 200, r)
    r = call("GET", "/api/v1/role-manager/grants", token=bob_t0, tenant=BANNERLORD)
    bob_t1 = r.refreshed_token
    check("S-3", "bob's pre-grant token gets administrator access plus a refresh header", r.status == 200 and bob_t1, r)
    r = call("DELETE", "/api/v1/role-manager/grants", token=alice.token, tenant=BANNERLORD, body={"userId": bob.id, "integration": "NexusMods", "role": "administrator"})
    check("S-3", "alice revokes the grant", r.status == 200, r)
    r = call("GET", "/api/v1/role-manager/grants", token=bob_t1, tenant=BANNERLORD)
    check("S-3", "a token minted while administrator is refused after revocation", r.status == 403, r)
    bob_t2 = r.refreshed_token
    check("S-3", "...and that response carries a re-minted token", bool(bob_t2))

    # ---------------------------------------------------------------- S-8: a refresh keeps the session identity
    r = call("POST", "/api/v1/authentication/logout", token=bob_t2)
    check("S-8", "logout with the latest re-minted token", r.status == 200, r)
    for name, t in [("original", bob_t0), ("first re-mint", bob_t1), ("second re-mint", bob_t2)]:
        check("S-8", f"the {name} token of the signed-out session is rejected", profile_status(t) == 401)

    # ---------------------------------------------------------------- S-9: logout survives a restart
    bob.refresh()
    other_session = register("bob").token
    call("POST", "/api/v1/authentication/logout", token=bob.token)
    check("S-9", "a signed-out token is rejected before restart", profile_status(bob.token) == 401)
    restart_app()
    check("S-9", "...and after restart", profile_status(bob.token) == 401)
    check("S-9", "the same user's other session still works", profile_status(other_session) == 200)
    bob.token = other_session

    # ---------------------------------------------------------------- S-16: concurrent logouts of one token
    statuses = []
    for _ in range(4):
        doomed = register("bob").token
        with ThreadPoolExecutor(8) as ex:
            statuses += [r.status for r in ex.map(lambda _: call("POST", "/api/v1/authentication/logout", token=doomed), range(8))]
        check("S-16", "the token is rejected after a burst of logouts", profile_status(doomed) == 401)
    check("S-16", "a burst of logouts with one token never answers 5xx", all(s < 500 for s in statuses), sorted(set(statuses)))
    check("S-16", "...at least one of each burst succeeds", statuses.count(200) >= 4, statuses)
    check("S-16", "bob's live session survived the bursts", profile_status(bob.token) == 200)

    # ---------------------------------------------------------------- S-17: confirmation email reaches the mail server
    mailbox = f"dora-{uuid.uuid4().hex[:8]}@livetest.invalid"
    r = call("POST", "/api/v1/nexus-mods/register-via-api-key", body={"apiKey": "key-dora", "email": mailbox})
    check("S-17", "registration with an email succeeds", r.status == 200, r)
    dora_token = r.value["token"] if r.status == 200 else None
    mails = mail_to(mailbox)
    check("S-17", "the confirmation email is delivered", len(mails) == 1, [m.get("Subject") for m in mails])
    token_match = re.search(r"confirm-email\?token=([^\s\"'<>]+)", mails[0]["Text"]) if mails else None
    check("S-17", "...and carries a confirmation link", token_match, mails[0]["Text"][:300] if mails else "")
    if token_match and dora_token:
        r = call("POST", "/api/v1/app-user/confirm-email", token=dora_token, body={"token": urllib.parse.unquote(token_match.group(1))})
        check("S-17", "the emailed token confirms the address", r.status == 200, r)
        r = call("GET", "/api/v1/app-user/profile", token=r.refreshed_token or dora_token)
        check("S-17", "...and the profile shows it confirmed", r.status == 200 and r.value["emailConfirmed"], r)

    # ---------------------------------------------------------------- S-5: API keys cannot drive identity or sessions
    create_api_key(bob)
    check("S-5", "an API key still reads ordinary endpoints", call("GET", "/api/v1/user/integrations", apikey=bob.api_key).status == 200)
    for method, path, body in [
        ("POST", "/api/v1/app-user/update-profile", {"username": "pwned"}),
        ("POST", "/api/v1/authentication/logout", None),
        ("POST", "/api/v1/authentication/logout-everywhere", None),
        ("GET", "/api/v1/steam/open-id-link-url", None),
        ("POST", "/api/v1/steam/add-link", {"queries": steam_assertion("76561198000000999")}),
        ("DELETE", "/api/v1/steam/remove-link", None),
        ("GET", "/api/v1/discord/o-auth-url", None),
        ("POST", "/api/v1/discord", {"code": "x"}),
        ("POST", "/api/v1/user/integrations/merge", {"ticket": "x"}),
        ("POST", "/api/v1/user/integrations/NexusMods/detach", None),
        ("GET", "/api/v1/user/api-keys", None),
    ]:
        r = call(method, path, apikey=bob.api_key, body=body)
        check("S-5", f"an API key is refused on {method} {path}", r.status in (401, 403), r)
    check("S-5", "a bearer session may still update the profile",
          call("POST", "/api/v1/app-user/update-profile", token=bob.token, body={"username": "bob2"}).status == 200)

    # Both credentials at once resolve to the key's owner; one's own session must not unlock bearer-only endpoints for them.
    mallory = register("mallory")
    r = call("POST", "/api/v1/app-user/update-profile", token=mallory.token, apikey=bob.api_key, body={"username": "pwned"})
    check("S-5", "a session plus someone else's API key is refused as ambiguous", r.status == 400, r)
    bob_name = (call("GET", "/api/v1/app-user/profile", token=bob.token).value or {}).get("name")
    check("S-5", "...and the key owner's profile is unchanged", bob_name == "bob2", bob_name)
    r = call("GET", "/api/v1/steam/open-id-link-url", token=mallory.token, apikey=bob.api_key)
    check("S-5", "...and no Steam link nonce is issued for the key owner", r.status == 400, r)
    check("S-5", "the same session alone still reaches the endpoint",
          call("GET", "/api/v1/steam/open-id-link-url", token=mallory.token).status == 200)

    # ---------------------------------------------------------------- S-10: API keys and non-public tenants
    create_api_key(alice)
    check("S-10", "a super admin's API key reaches Rimworld (non-public)", call("GET", "/api/v1/crash-reports/stats", apikey=alice.api_key, tenant=RIMWORLD).status == 200)
    check("S-10", "a plain user's API key is still refused there", call("GET", "/api/v1/crash-reports/stats", apikey=bob.api_key, tenant=RIMWORLD).status == 403)
    r = call("POST", "/mcp", apikey=alice.api_key, tenant=RIMWORLD, headers={"Accept": "application/json, text/event-stream"},
             body={"jsonrpc": "2.0", "id": 1, "method": "tools/call", "params": {"name": "get_fingerprint_summary", "arguments": {"fingerprint": "AAAA|BBBB,CCCC"}}})
    check("S-10", "MCP over an API key works on Rimworld", r.status == 200, r)
    check("S-15", "an MCP fingerprint with | and , reaches the query without a filter parse error",
          "No such fingerprint is visible to you" in str(r.body), r)

    # ---------------------------------------------------------------- S-1: assertions must be made for this site
    for name, a in [
        ("return_to of another site", steam_assertion("76561198000000111", "https://attacker.example/steam-openid-callback")),
        ("op_endpoint not Steam", steam_assertion("76561198000000111", **{"openid.op_endpoint": "https://evil.example/openid/login"})),
        ("claimed_id differs from identity", steam_assertion("76561198000000111", **{"openid.identity": "https://steamcommunity.com/openid/id/76561198000000112"})),
        ("return_to not signed", steam_assertion("76561198000000111", **{"openid.signed": "signed,op_endpoint,claimed_id,identity,response_nonce"})),
    ]:
        m = mark()
        r = call("POST", "/api/v1/steam/register-via-open-id", body={"queries": a})
        check("S-1", f"refused before asking Steam: {name}", r.status == 400 and "check_authentication" not in since(m), r)
    m = mark()
    r = call("POST", "/api/v1/steam/register-via-open-id", body={"queries": steam_assertion("76561198000000111"), "email": "carol@livetest.invalid"})
    check("S-1", "a valid assertion for this site registers carol, asking Steam once", r.status == 200 and since(m).count("check_authentication") == 1, r)
    carol_token = r.value["token"] if r.status == 200 else None

    # ---------------------------------------------------------------- S-11: merged-away accounts lose their sessions
    r = call("POST", "/api/v1/steam/add-link", token=bob.token, body={"queries": steam_assertion("76561198000000111", steam_link_return_to(bob))})
    conflict = (r.value or {}).get("conflict") or {}
    check("S-11", "linking carol's Steam to bob reports a mergeable conflict", r.status == 200 and conflict.get("mergeTicket"), r)
    check("S-11", "carol's token works before the merge", profile_status(carol_token) == 200)
    check("S-11", "bob redeems the merge ticket", call("POST", "/api/v1/user/integrations/merge", token=bob.token, body={"ticket": conflict.get("mergeTicket")}).status == 200)
    check("S-11", "carol's token is rejected right after the merge", profile_status(carol_token) == 401)

    # ---------------------------------------------------------------- S-2: link nonces are bound to the account
    rt_alice = steam_link_return_to(alice)
    check("S-2", "the link URL carries a nonce in return_to", "link=" in rt_alice, rt_alice)
    r = call("POST", "/api/v1/steam/add-link", token=bob.token, body={"queries": steam_assertion("76561198000000333", rt_alice)})
    check("S-2", "bob cannot use alice's nonce (the CSRF case)", r.status == 400, r)
    r = call("POST", "/api/v1/steam/add-link", token=alice.token, body={"queries": steam_assertion("76561198000000333")})
    check("S-2", "a link without a nonce is refused", r.status == 400, r)
    rt_alice = steam_link_return_to(alice)
    r = call("POST", "/api/v1/steam/add-link", token=alice.token, body={"queries": steam_assertion("76561198000000333", rt_alice)})
    check("S-2", "alice links with her own nonce", r.status == 200 and (r.value or {}).get("linked"), r)
    r = call("POST", "/api/v1/steam/add-link", token=alice.token, body={"queries": steam_assertion("76561198000000333", rt_alice)})
    check("S-2", "the same nonce cannot be used twice", r.status == 400, r)
    loose = steam_assertion("76561198000000444")
    loose["link"] = steam_link_return_to(alice).split("link=")[1]
    check("S-2", "a nonce outside the signed return_to is ignored", call("POST", "/api/v1/steam/add-link", token=alice.token, body={"queries": loose}).status == 400)
    check("S-1", "sign-in through the linked Steam id works without a nonce",
          call("POST", "/api/v1/steam/authenticate-via-open-id", body={"queries": steam_assertion("76561198000000333")}).status == 200)

    # ---------------------------------------------------------------- S-13: Discord linked roles for a super admin
    m = mark("discord.jsonl")
    r = call("POST", "/api/v1/discord", token=alice.token, body={"code": "discord-alice"})
    pushed = [x for x in jsonl_since(m, "discord.jsonl") if x.get("kind") == "role-connection"]
    check("S-13", "linking Discord pushes administrator=1 for a super administrator",
          r.status == 200 and pushed and '"butradministrator":1' in pushed[-1]["body"].replace(" ", ""), (r, pushed))

    eve = bug_hunt_checks(alice)

    # ---------------------------------------------------------------- S-15: escaping, OAuth state, rate limit
    m = mark()
    call("POST", "/api/v1/gog", token=alice.token, body={"code": "a&grant_type=evil b"})
    gog = [line for line in since(m).splitlines() if "gog token" in line]
    check("S-15", "the GOG code is URL-escaped", gog and "code=a%26grant_type%3Devil%20b" in gog[-1], gog)
    check("S-15", "Nexus Mods OAuth with an unknown state is refused",
          call("POST", "/api/v1/nexus-mods/authenticate-via-o-auth-2", query={"code": "c", "state": str(uuid.uuid4())}).status == 400)
    state = call("GET", "/api/v1/nexus-mods/o-auth-url").value["state"]
    m = mark()
    call("POST", "/api/v1/nexus-mods/authenticate-via-o-auth-2", query={"code": "c1", "state": state})
    nx = [line for line in since(m).splitlines() if "nexus oauth token" in line]
    check("S-15", "with a known state the server supplies its own PKCE verifier", nx and "has_verifier=True" in nx[-1], nx)
    m = mark()
    r = call("POST", "/api/v1/nexus-mods/authenticate-via-o-auth-2", query={"code": "c2", "state": state})
    check("S-15", "a state is single-use", r.status == 400 and "nexus oauth token" not in since(m), r)

    # Last: this exhausts the anonymous bucket of 127.0.0.1 for a minute.
    codes = [call("POST", "/api/v1/nexus-mods/authenticate-via-api-key", body={"apiKey": "nobody"}).status for _ in range(65)]
    check("S-15", "anonymous sign-in is rate limited", 429 in codes, codes)
    # Same policy, keyed by user; an unchanged username sends no mail, so the confirmation cooldown cannot answer 429.
    r = call("POST", "/api/v1/app-user/update-profile", token=bob.token, body={"username": "bob2"})
    check("S-15", "a signed-in caller keeps its own bucket", r.status == 200, r)
    r = call("POST", "/api/v1/nexus-mods/authenticate-via-api-key", token=eve.token, body={"apiKey": "nobody"})
    check("S-28", "a bearer token does not lift the anonymous sign-in limit", r.status == 429, r)

    return summary()


if __name__ == "__main__":
    sys.exit(main())
