# Phase 9 local release operations

These scripts prepare a single-host local demonstration. They do not start a public tunnel, edit DNS, access `SmartFarmMiniDb`, enable MQTT, create/dispatch commands, or activate hardware.

## Disposable database initialization

Toolchain/identity guard: the script requires the official EF CLI 10.0.16 at `D:\Tools\SmartFarmDotNet10_1016\phase9-tools\dotnet-ef.exe`. Install it to that local tools directory with `dotnet tool install --tool-path D:\Tools\SmartFarmDotNet10_1016\phase9-tools dotnet-ef --version 10.0.16`; the script checks the pinned SDK, runtimes, and CLI before it creates a database. It verifies the logical `sqllocaldb info MSSQLLocalDB` name/owner/running state and matches the pipe identifier to dynamic `@@SERVERNAME`, then connects only to `(localdb)\MSSQLLocalDB`. Post-migration it also requires zero `DeviceCommands`, `PlantDoctorScans`, and `PlantDoctorChatMessages` rows.

Choose a fresh, unique name matching `SmartFarmMini_Phase9_Demo_XXXXXXXX` (eight hexadecimal characters). The script aborts if the name exists, creates only that database, pins EF to the name, disables MQTT/commands/ACK, applies the current 13 migration IDs, then verifies all 13 history rows. A failed run intentionally leaves the new database for inspection; it never drops or overwrites a database.

```powershell
& .\scripts\phase9-release\Initialize-Phase9DemoDatabase.ps1 `
  -DatabaseName SmartFarmMini_Phase9_Demo_A1B2C3D4 `
  -ApplyMigrations -WhatIf
```

Remove `-WhatIf` only when the generated name is confirmed unused and you intend to create that disposable DB. Create the demo account and device only through the normal registration/device APIs while running a loopback-only bootstrap backend with MQTT, command creation/dispatch, ACK, camera test provider, and Plant Doctor disabled. Keep the generated demo password in a user-scoped DPAPI file under `%LOCALAPPDATA%\SmartFarmMini\Phase9\secrets`; never commit or put it in a report.

The Phase 9 fixture uses a synthetic-only account/device and nine explicitly synthetic SensorReadings. The device remains `IsOnline=false`; these values are for UI/history walkthroughs and are not MQTT or physical telemetry evidence. `Seed-Phase9SyntheticReadings.ps1` is restricted to `SmartFarmMini_Phase9_Demo_6C12A4F9`, verifies the current Windows LocalDB owner and dynamic SQL pipe/server identity, and supports `-WhatIf`. Its SQL transaction refuses an unexpected account/device, any existing readings, or any DeviceCommands. The seed is a one-time insert; do not rerun after it succeeds.

Phase 10 Release B is pinned to the sanitized restored clone `SmartFarmMini_Phase9_Demo_9C4F18A2`. Do not substitute the source database or another name: the launcher and retention worker fail closed unless the exact clone identity is selected. Current clone evidence: 13 migration records, one demo user, one synthetic device, nine synthetic readings, zero device commands, and clean `DBCC CHECKDB`. The source database was not changed by clone sanitation.

## Release configurations

Release B is the only launcher mode: `PlantDoctor:Release:EnableImageAssessment=false`, `PlantDoctor:Release:EnableChat=false`, `VITE_PLANT_DOCTOR_ENABLED=false`, and `Authentication:RegistrationEnabled=false`; API routes must reject scans/chat/registration server-side. The loopback readiness contract verifies the effective booleans before the frontend proxy is started, and the proxy blocks `/health*`. `deploy/release-config/phase9-release-b-safe.example.json` is the safe fallback template. `phase9-release-a-evaluation.example.json` exists only to document the full-A test configuration; it is explicitly not deployable/launchable until image grounding and abuse gates independently pass. Both configurations keep command creation/dispatch, ACK subscriptions, MQTT and automatic irrigation evaluation disabled; automatic irrigation remains dry-run only.

Startup requires a `SMARTFARM_PHASE9_JWT_SECRET` user environment variable of at least 64 characters; scripts never print it. Logs are stored only under the Phase 9 LocalAppData data root. The backend uses a private rotating log with a 5 MiB per-file cap and four rotated files plus the active file (25 MiB maximum); it records warning-level events, redacts common credential forms, and omits exception messages. Startup removes only GUID-named prior run directories older than 14 days or beyond the nine newest; it does not delete the current run.

The opt-in demo retention worker starts only in Production when explicitly enabled, after a five-minute initial delay, and only for the exact clone database above on `(localdb)\MSSQLLocalDB`. It runs every six hours and deletes at most 250 eligible old rows per table per cycle: readings older than 30 days; resolved alerts older than 90 days; expired/revoked refresh sessions older than seven days; system logs older than 14 days; irrigation history older than 90 days; and Plant Doctor history older than 30 days. It never targets users, devices, profiles, `DeviceCommands`, aggregates, active alerts or unresolved irrigation. Stale GUID-named `.jpg.tmp` files older than 24 hours are removed only under the exact private Phase 9 snapshots folder. Current Release B explicitly disables camera monitoring; its store additionally rejects writes beyond the 512 MiB quota. The retention action is bounded but destructive on eligible old rows; inspect counts before changing retention settings.

Local run: omit `-TrustCloudflareClientIp`. The proxy then strips caller-supplied forwarded-IP headers and leaves peer identity as loopback. A future, separately approved tunnel-only run can pass `-TrustCloudflareClientIp -PublicOrigin https://<approved-hostname>`; this requires Cloudflare to overwrite `CF-Connecting-IP` and the Backend to trust forwarded headers only from loopback. The switch does not start `cloudflared` or expose any port. Treat this PowerShell launcher as the supported entry point because it binds the Backend and proxy to loopback and verifies database identity and all control locks before readiness.

Cloudflare configuration remains a template. DNS and Named Tunnel activation require separate approval after security QA.
