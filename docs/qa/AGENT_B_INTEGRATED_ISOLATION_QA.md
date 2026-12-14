# Agent B — independent integrated fixture, guard and historical-data QA

Date: 2026-12-11, Asia/Saigon. Scope: inspect source, preserved artifacts, process identity/environment and coordinator database-audit receipts; do not implement, query databases, change services or rerun tests.

## Verdict

- **PASS:** isolated provisioning, actual runtime guard environment, historical preservation within the recorded audit scope, ordinary-user alert acknowledgement, populated history/mode views, and readiness for a local commit limited to the approved two fixes.
- **FAIL:** irrigation-history same-day/end-date inclusion. This is a preexisting History page defect confirmed by actual UI evidence and independently traced to source. Overall history acceptance/promotion remains held; the approved five-file fixes do not repair this separate defect.
- **NOT VERIFIED:** physical relay/pump/camera/electrical safety and complete telemetry-only Phase7 runtime promotion. No such coverage is inferred from fixture UI or mock data. Physical actuator remains NO-GO.

## Independent checks performed

1. Read `FixtureTool/Program.cs`, `fixture-manifest.json`, pre-UI and final audit receipts. The provisioner hardcodes the previously disposable source database, creates a unique collision-checked clone, performs COPY_ONLY/checksummed backup/restore, and uses Domain entities before one EF SaveChanges. No Migrate/EnsureCreated, live application database, firmware or actuator path is invoked.
2. Independently counted all baseline row hashes: **36,506 inherited rows**, matching every per-table manifest count. Independently hashed the backup file (without reading/exposing contents); SHA256 matches manifest `B2CC26002B1EB9F57D71C3E00541D7688E8EA6FBAF2A95E659E10033CC27F66D`. No private credentials file was opened.
3. Inspected `fixture-final-audit.json`: PASS, zero inherited row differences, unchanged source-command fingerprint and migration fingerprint. These final database conclusions are based on the coordinator's recorded read-only EF/SQL audit and independently reviewed audit implementation; Agent B did not issue another database query.
4. Independently verified **27 indexed static artifacts, including10screenshots**, each byte length and SHA256 matched, no missing/null-hash/mismatched indexed artifact. Live process logs/private files are excluded from the static index. This report was authored afterward and is outside that27-file index until the coordinator optionally refreshes it.
5. Read actual process identities: API dotnetPID30684 is child of wrapper19100 and runs the integrated WebAPI DLL; frontend nodePID7108 is child of wrapper15592 and uses the integration Vite config. Both actual listeners are127.0.0.1 only at5418/5373. Process reads were read-only; no service was stopped or restarted by Agent B.
6. Read actual environment from those two processes with a strict whitelist using psutil, case-insensitive Windows key matching. JWT/password values were never requested or printed. Backend connection string targets exactly `SmartFarmPhase7BrowserQA_20261211_774eb6cd`, distinct from original disposable source `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38` and from a live application DB.

## Actual runtime guards — PASS

Backend PID30684 environment:

| Setting | Observed value |
| --- | --- |
| ASPNETCORE_ENVIRONMENT / DOTNET_ENVIRONMENT | Testing / Testing |
| ASPNETCORE_URLS | http://127.0.0.1:5418 |
| Mqtt__Enabled / CommandDispatchEnabled | false / false |
| Mqtt__AcknowledgementTopicFilter | empty |
| CommandQueue__CommandCreationEnabled | false |
| ManualIrrigation__Enabled | false |
| AutomaticIrrigation__EvaluationEnabled / DryRun | false / true |
| AlertEngine__Enabled / SensorAggregation__Enabled | false / false |
| RuntimeWorkers__EnableInDevelopment | false |
| CameraMonitoring__Enabled / EnableTestProvider | true / true |
| Camera snapshot storage | this isolated evidence directory/private-snapshots |

Frontend PID7108 environment additionally confirms `VITE_API_BASE_URL=http://127.0.0.1:5373`, `VITE_E2E_MODE=true`, `VITE_CONTROL_DISABLED=true`. Its proxy targets localhost5418. Camera provider test activation does not enable physical controls.

## Fixture disposition and historical integrity — PASS

- New owner `4068913e-34d8-4d31-b7a7-4d0a83347946`, claim User, no Admin claim in the recorded fixture state. Password login and ordinary-user UI evidence are in `browser-alerts-evidence.json`.
- Device `553ac0d2-62b5-41fc-9985-c36174bd04ad`: inactive, offline, not deleted; uniquely labeled QA Phase7 TEST ONLY. No hardware device mutation is part of this fixture.
- Alert `6b303e14-973c-43c6-93f4-465843a439d6`: pre-UI unresolved; final resolved at01:44:50.4437136UTC, `ResolutionType=1` (ManualAcknowledgement). `alerts-before-resolve.jpg` and `alerts-resolved.jpg` visibly show the owner-scoped fixture and unresolved count1→0. Post-refresh DOM retains manual acknowledgement; later screenshot also retained. No claim that the underlying condition recovered.
- Manual log `30460397-8fab-4425-a3b0-906d68d87714`: Stopped,09Dec05:00UTC,11seconds. Automatic log `8c664356-c61b-4974-8cb0-a65d428eb7d5`: Stopped,10Dec05:00UTC,23seconds. Both `DeviceReportedCompleted=false`, explicit TEST ONLY/no-pump note. Domain constructors initially InProgress were immediately transitioned through `Stop` before the sole fixture SaveChanges, so no active control session was persisted by provisioning.
- Audited rule `bff571ba-5b70-46fa-8b8c-424143ab19ea` remains disabled with its dry-run history; unused-rule UI deletion succeeded. Final fixture command count0, active log count0, enabled rule count0. The clone legitimately inherits five original command rows; the claim is zero new fixture commands, not a globally empty command table.
- Camera `bee57a2e-7c74-4a32-a450-6fedc76b73fa` is disabled, soft-deleted and unlinked after testing, with one retained snapshot. Final audit uses IgnoreQueryFilters for this observation, avoiding a false claim that absence from the default camera query means physical removal. No camera/history bypass cleanup occurred.
- Final audit reports all36,506 inherited rows unchanged, five source command rows unchanged and migration history unchanged. No source/live database mutation is needed to obtain this outcome; approved fixture writes occurred only in the new clone.

## Separate end-date defect — FAIL, keep promotion held

I independently read the History frontend and repository and identified the boundary problem before the coordinator's targeted UI reproduction. `frontend/smartfarm-web/src/pages/History/index.tsx:57–58` parses date-only from/to values using `new Date(value).toISOString()`. Inputs are type=date (around198/214). `IrrigationLogRepository.GetPagedAsync` applies `StartedAtUtc <= toUtc`, making the selected end date midnight rather than including that calendar day.

Confirmed UI reproduction: select fixture device and From10/12/2026, To10/12/2026; expected10Dec12:00local Automatic23s row is excluded (zero rows), visible in `history-date-inclusion.jpg`. Broaden To11/12/2026; the23s row returns (`history-date-broadened.jpg`). `history-populated.jpg` independently shows both terminal fixture rows before filtering. `browser-history-evidence.json` records actual clicks/fills/selects. Therefore populated/mode paths PASS, but full date-filter acceptance FAIL; a broad date window is not sufficient to claim correct same-day semantics.

No date fix was made under the approved two-fix patch. A separate scoped change and affected UI regression are required before calling history acceptance complete. No firmware, actuator or global dispatcher action would help resolve this software defect.

## Phase7 preservation and integration scope

Protected worktree still HEAD `335b4087f4797d1481f59dc3d0d1ef57761a6a2c`, tracked status clean. Independently rehashed its five recorded guard/schema files: all match original preservation receipt. Integrated checkout is separate branch `codex/phase7-browser-acceptance`; observed delta remains the exact five approved files,43insertions/5deletions. Original guard/config/schema source is preserved. New checkout Start/Stop launcher raw hashes differ solely by checkout line endings; CRLF→LF normalized texts are identical, so do not inaccurately call cross-checkout files byte-identical.

Reuse targeted integrated evidence:41backend tests PASS;5Phase7 irrigation frontend tests PASS; build/typecheck completed. Agent B ran none of those tests again. The earlier active-feature10frontend tests are historical evidence and are not the count of integrated Phase7 tests.

Approved local five-file commit is ready within these limits; this is not approval to promote/merge or push. Promotion remains held by the separately confirmed date-filter failure and original physical safety NO-GO. Keep fixture clone/evidence for review; no database drop, restoration, service stop or remote change was performed by Agent B.
