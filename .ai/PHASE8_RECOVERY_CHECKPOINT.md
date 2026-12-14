# Phase 8 recovery checkpoint — local acceptance candidate

**Updated:** 2026-12-12, Asia/Ho_Chi_Minh. **Status:** local candidate complete; final local commit recorded below. No remote publication or public exposure.

## Git preservation state

- Branch: `codex/phase8-release-candidate`.
- Merge commit: `594218a7d26561e1b89b6d8097a3ebbf64c5dea0` (`Merge accepted Phase 7 and security integration`), with parents `5ca4e8d` and `81cfde6`. The merge completed locally; there are no unresolved conflict paths and no `MERGE_HEAD`.
- `develop` is the merge base (`f746c060fb6959928c0d2f09130ff94d5ac16d57`). The merge commit includes the reviewed 199-path Phase 7/security integration candidate. Phase 8 WIP is a separate staged candidate; unrelated untracked artifacts remain unstaged.
- Unrelated pre-existing untracked files preserved: `actuator_safety_core_tests.obj`, `command_protocol_tests.obj`, `firmware/esp32-camera/.vscode/`, `firmware/esp32-controller/SmartFarmMini/`.
- No remote mutation, public DNS/tunnel, live database, firmware, physical actuator, MQTT command or hardware action was performed.

## Current local code changes

- Added authenticated `/api/Auth/logout-all`, scoped to the authenticated user claim; only that user’s active, unexpired refresh tokens are revoked. SQL test verifies ownership isolation and idempotence.
- Retained request/exception log sanitization, Plant Doctor per-user request limits, single in-process inference slot with no queue, bounded image/model I/O, Ollama loopback binding, private snapshots, ownership checks and fail-closed actuator settings.
- Added exact-origin CORS validation and tests; added guarded same-origin frontend build markers and proxy health/debug path blocks.

## Latest evidence

- Isolated SDK: `D:\Tools\SmartFarmDotNet10_1016\dotnet.exe`, version 10.0.405; .NET and ASP.NET Core runtimes 10.0.16. Current WebAPI NuGet audit: no vulnerable packages.
- Backend full suite after latest backend edits: **379 passed, 31 skipped, 0 failed**, TRX `%TEMP%\SmartFarmPhase8TestResults\Phase8FinalBackend.trx`.
- Auth session change targeted controller + SQL fixture tests: **2/2 passed**, TRX `%TEMP%\SmartFarmPhase8TestResults\Phase8SessionRevocation.trx`; retained DB `SmartFarmMini_SessionRevoke_1124e21f953c41348821170e6e8b0e3e`.
- Independent QA reran the two targeted tests and confirmed 0 active refresh sessions for the tested account in `SmartFarmMini_Phase8_LocalDemo_20261212_A5EB08FF`.
- Local guarded runtime on ports 5287/5288 was started, health and proxy guards passed, Browser MCP session called logout-all (HTTP 200; two sessions revoked), then only the launcher-owned Backend/proxy were stopped. Ollama was left running on loopback. A final reload after shutdown correctly returned connection refused.
- Frontend baseline from this source set: 175/175 tests and typecheck/build passed; the most recent build warning is the large Sylva scene bundle. No frontend code changed after that verified build.
- Earlier real-image evaluation used 12 distinct licensed Commons photos; v8 had 13 uncertain scans, v9 sample took 14.016 s. Unsupported scene/disease details and citation entailment failures remain; no diagnostic accuracy claim is supported.
- Secret pattern scan found only dummy password assignments in a test fixture; no match values were printed. Binary/PDF/JPEG OCR scanning is not available in this environment, so do not claim a complete visual secret scan.

## Release blockers

1. Plant Doctor semantic grounding / real-image reliability is **FAIL / NO-GO** for public exposure.
2. AI rate limiting/inference serialization are process-local; no distributed budget or abuse control is verified.
3. Local launcher process-recovery, retention, proxy body/connection bounds and CSP require work before public use.
4. The acceptance database contains test records and is not a sanitized public demo DB.
5. Custom domain/Cloudflare zone, DNS, Named Tunnel, external HTTPS, SignalR and external login have not been verified; explicit user approval is required before any exposure.
6. Authenticated access JWTs are stateless until expiry. The incident JWT was already expired; all refresh sessions for the tested account are now revoked and SQL-confirmed inactive. Remove any obsolete saved autofill entry in Chrome Password Manager.
7. PDFs/DOCX were not OCR-scanned for embedded secrets; raster screenshots in the reviewed range were visually inspected without visible credentials. Full binary-document secret review remains incomplete. No remote push/PR or public deployment is authorized by this checkpoint.

See `.ai/PHASE8_FINAL_ACCEPTANCE_REPORT.md` and `.ai/PHASE8_DEPLOYMENT_RUNBOOK.md` for separate verdicts and permitted run commands.

## Final local Git state

- Integration merge: `594218a7d26561e1b89b6d8097a3ebbf64c5dea0`.
- Phase 8 completion commit and final HEAD are recorded in the delivery response and verified from Git after commit.
- Candidate source/report changes passed local whitespace checks and the listed automated regressions. Unrelated untracked artifacts remain untouched.
- Local demo processes were stopped with the owned launcher. No database, MQTT, hardware, DNS, tunnel, or remote repository changes were made.
