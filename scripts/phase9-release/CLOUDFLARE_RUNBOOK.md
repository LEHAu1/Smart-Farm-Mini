# Phase 9 Cloudflare Named Tunnel preparation

**Preparation only.** No account, hostname, DNS record, tunnel credential, cloudflared process, public URL, or router setting has been changed.

## Preconditions before requesting activation

1. Resolve all P0/release-critical P1s in `.ai/PHASE9_RELEASE_OPERATIONS_REPORT.md`; public Plant Doctor remains disabled (Release B).
2. Create a fresh sanitized Phase 9 demo DB and verify its exact identity, 13 migration rows, zero `DeviceCommands`, synthetic-only test accounts/data, and dedicated retention. Do not clone acceptance/production data.
3. Build an immutable release package from the exact approved commit. Verify package manifest hashes and clean source ancestry.
4. Pass PS 5.1 start, failure recovery, stop and rollback tests. Prove only loopback ports 5290/5291 are listening. Verify registration/Plant Doctor/commands/MQTT/ACK/automatic evaluation booleans through loopback health before proxy startup.
5. Test Cloudflare client-IP forwarding, auth quotas, CSP, request limits, SignalR and browser workflows through a local tunnel simulation or approved external window.
6. Verify account access, MFA, exact zone ownership, plan constraints and an operator-approved hostname. Keep tunnel credentials outside the repository and use least-privilege storage.

## Intended topology

`Public HTTPS -> Cloudflare Named Tunnel -> 127.0.0.1:5290 proxy -> 127.0.0.1:5291 ASP.NET Core API/SignalR`.

The proxy must remain loopback-only. SQL Server LocalDB, Ollama, MQTT, private snapshots, backend port 5291, development services and `/health*` must stay private. Do not configure router port forwarding.

The proxy can optionally trust only the Cloudflare-provided `CF-Connecting-IP` value and overwrite `X-Forwarded-For`; it strips caller-provided forwarded headers. Backend must trust forwarded headers only from loopback. This still needs an external ingress test and must not be treated as proof of origin provenance on an arbitrary local network.

## Activation and rollback

Only after a separate explicit approval: create the Named Tunnel in the operator's Cloudflare account, store its credentials JSON outside Git, populate a local copy of the example config, add the exact approved DNS route, then start the approved `cloudflared` process. Verify external HTTPS, login/registration-disabled response, dashboard, SignalR, telemetry display and that health/debug paths are denied. No public deployment is considered complete until these exact checks pass.

For rollback, stop the owned `cloudflared` process, remove only the approved demo hostname route from the tunnel, verify external requests no longer reach the origin, then stop Phase 9 processes with the identity-checked stop script. Do not change other DNS records or restore any database unless a separately rehearsed rollback requires it.
