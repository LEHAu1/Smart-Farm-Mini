# Phase 10 recovery checkpoint

**Date:** 2026-12-13 (Asia/Ho_Chi_Minh)
**Branch:** `codex/phase10-public-demo-delivery`
**Base HEAD:** `ee7a58a0bb6962a8ac4e6249a7e9dea8cb173070`
**Runtime-tested Phase 9 application SHA:** `10d685c6acc1e76dee8dc923fa8c0c608bff27f4`
**Phase 10 source commit:** pending local integration QA; no remote operation.

## Preserved state

- The accepted Phase 9 baseline and existing commits remain unchanged.
- Preserved unrelated untracked files: `actuator_safety_core_tests.obj`, `command_protocol_tests.obj`, `firmware/esp32-camera/.vscode/`, and `firmware/esp32-controller/SmartFarmMini/`.
- No DNS/tunnel, public listener, live database, MQTT, firmware, or hardware action has occurred.
- Release A stays experimental. Release B keeps registration, camera, Plant Doctor, MQTT, commands, ACK, irrigation evaluation, and physical control disabled; automatic irrigation is dry-run only.

## Local Phase 10 changes

- Release B frontend labels saved readings as illustrative, separates Backend/MQTT/SignalR/device state, clarifies last contact versus last measurement, and gates Google Identity Services behind explicit verified configuration.
- Loopback proxy and Kestrel have bounded body, header, connection, timeout, and SignalR limits; proxy blocks health/docs/private paths and enforces same-origin CSP with no GSI resources.
- Backend warning logs use a bounded rotating private log (5 MiB x five files); sensitive assignments/JWT/Bearer strings are redacted and exception messages omitted.
- Retention is opt-in and pinned to exact clone `SmartFarmMini_Phase9_Demo_9C4F18A2` on `(localdb)\\MSSQLLocalDB`; bounded age cleanup excludes accounts, devices, commands, aggregates, active alerts, and unresolved irrigation. Startup enables it only in Release B after an initial delay.
- Release manifest records Release B security/control settings; CI explicitly fails on backend vulnerability findings and runs proxy tests.
- No migration source or model snapshot changes.

## Database/backup evidence

- Source `SmartFarmMini_Phase9_Demo_6C12A4F9` backup: `D:\\SmartFarmPhase10Backups\\SmartFarmMini_Phase9_Demo_6C12A4F9_20261213_001.bak`; COPY_ONLY/CHECKSUM, RESTORE VERIFYONLY, FILELISTONLY passed. SHA-256 `C3070B688EAA71AA05875917C9D2D54A600BAFBBDE0F9CFBCAD71790608AD192`.
- Restored separate clone `SmartFarmMini_Phase9_Demo_9C4F18A2` with separate MDF/LDF and no overwrite. DBCC CHECKDB clean.
- Current clone read-only identity/data verification: 13 migrations, 1 user, 1 device, 9 readings, 0 commands, 1 refresh token. Current age-eligible retention rows: zero across every configured database table. CameraSnapshots: zero.
- Source was not changed by clone sanitation. No live database was accessed.

## Verification evidence

- Backend: 418 passed, 31 skipped, 0 failed (449 total); SQL integration opt-in disabled. Independent QA rerun passed. Focused bounded logger tests: 2/2 passed.
- Frontend: 195 passed across 33 files; typecheck and production build passed. Large Three.js chunk warning remains.
- Proxy tests: 2/2 passed, including body/header/concurrency/SignalR limits and safe tunnel-origin checks.
- Windows PowerShell 5.1 parser passed both Release B scripts; CI YAML parses.
- Pinned .NET SDK 10.0.405 and runtimes 10.0.16 verified; EF CLI 10.0.16 reports no pending model changes. Backend vulnerability JSON reported no findings; `npm audit --audit-level=high` reports zero vulnerabilities.
- Gitleaks staged scan passed after converting the RFC WebSocket test key to runtime-generated data. No credential values were emitted.
- Local release runtime/Browser MCP acceptance is the next verification gate. CI for Phase 10 candidate has not run.

## Cloud/public boundary

- cloudflared is installed and signed, but local version is 2026.5.2; no Named Tunnel was found. Local account certificate exists but its content was not inspected.
- Purchased hostname/zone identity and public-exposure approval remain unavailable. No DNS or tunnel changes occurred.
- Public exposure remains blocked until local runtime/Browser QA, exact-commit CI, external prerequisites, and separate public-exposure approval pass.