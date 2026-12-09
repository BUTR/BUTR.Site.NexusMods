#!/bin/sh
# Container entrypoint: trust the proxy's CA (this container only), install the dummy config, start the server.
set -e
cp /mitm/mitmproxy-ca-cert.pem /usr/local/share/ca-certificates/livetest-mitm.crt
update-ca-certificates >/dev/null 2>&1
# Per-test overrides (set_app_env in tests/livetest.py): KEY=value lines, ASP.NET section keys as Section__Key.
if [ -f /app/livetest.env ]; then set -a; . /app/livetest.env; set +a; fi
cp /cfg/appsettings.LiveTest.json "/app/appsettings.${ASPNETCORE_ENVIRONMENT}.json"
cd /app
exec dotnet BUTR.Site.NexusMods.Server.dll
