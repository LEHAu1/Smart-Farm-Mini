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

## Release configurations

Release B is the only launcher mode: `PlantDoctor:Release:EnableImageAssessment=false`, `PlantDoctor:Release:EnableChat=false`, `VITE_PLANT_DOCTOR_ENABLED=false`, and `Authentication:RegistrationEnabled=false`; API routes must reject scans/chat/registration server-side. The loopback readiness contract verifies the effective booleans before the frontend proxy is started, and the proxy blocks `/health*`. `deploy/release-config/phase9-release-b-safe.example.json` is the safe fallback template. `phase9-release-a-evaluation.example.json` exists only to document the full-A test configuration; it is explicitly not deployable/launchable until image grounding and abuse gates independently pass. Both configurations keep command creation/dispatch, ACK subscriptions, MQTT and automatic irrigation evaluation disabled; automatic irrigation remains dry-run only.

Startup requires a `SMARTFARM_PHASE9_JWT_SECRET` user environment variable of at least 64 characters; scripts never print it. Logs are stored only under the Phase 9 LocalAppData data root; startup removes at most older-than-14-day or excess previous GUID-named run directories. The active log files still lack a hard byte cap, so public deployment remains blocked pending effective rotation/size enforcement. The backend uses warning-level console logging to reduce normal volume.

Local run: omit `-TrustCloudflareClientIp`. The proxy then strips caller-supplied forwarded-IP headers and leaves peer identity as loopback. A future, separately approved tunnel-only run can pass `-TrustCloudflareClientIp`; this requires Cloudflare to overwrite `CF-Connecting-IP` and the Backend to trust forwarded headers only from loopback. The switch does not start `cloudflared` or expose any port.

Cloudflare configuration remains a template. DNS and Named Tunnel activation require separate approval after security QA.
