# Phase 7 Local Demo Guide

## Isolated demo profile

The Phase 7 scripts are pinned to `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38` on `(localdb)\MSSQLLocalDB`. They require the exact 12 migration IDs, sufficient space on C: and D:, free ports 5218/5173/5293, and health flags that keep command creation, command dispatch, and ACK subscription disabled. Backend temp files and Screen Capture storage are configured on D:. Credentials are read from the existing local .NET User Secrets store and are never printed.

Machine-specific paths live outside Git in `%LOCALAPPDATA%\SmartFarmMini\Phase7Demo\settings.json`. The scripts do not run migrations, delete files, change data, or stop processes they did not start.

## Start

Open Windows PowerShell 5.1 in the isolated release worktree:

```powershell
Set-Location 'C:\Users\Lenovo\AppData\Local\Temp\SmartFarmDeadlineIntegration_20261207'
\.ai\Start_Phase7_Demo.ps1
```

Expected addresses after a clean start:

- Frontend: `http://127.0.0.1:5173`
- Backend health: `http://127.0.0.1:5218/health/ready`
- Plant source: `http://127.0.0.1:5293/screen-capture-plant-demo.html`

On 08/12/2026, the launcher verified database identity/migrations and disk requirements, then failed closed because port 5218 was already occupied. It did not terminate or replace the process. A repeatable full clean startup has therefore **not** been demonstrated while the existing services own these ports.

## Stop

```powershell
Set-Location 'C:\Users\Lenovo\AppData\Local\Temp\SmartFarmDeadlineIntegration_20261207'
\.ai\Stop_Phase7_Demo.ps1
```

The shutdown script checks the recorded PID, process start time, command line, worker role, and database marker before stopping a recorded process. If a port belongs to another process, it leaves that process untouched.

## Recovery / offline presentation

If disk space or any identity/health guard fails, stop and use the offline evidence images and report. Do not use the old E2E launcher, the Development database, `SmartFarmMiniDb`, or another clone. Never free disk space by deleting unknown user files. Keep the SQL clone and its D: snapshot storage intact.

## Safety

Telemetry subscription is enabled for `FARM-ESP32-001` over TLS. Command creation, dispatch and acknowledgement subscription remain disabled. Automatic irrigation is dry-run only. No physical camera or pump behavior is represented by the Screen Capture software source.
