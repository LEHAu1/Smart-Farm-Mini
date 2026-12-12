# Smart Farm Mini — Phase 4 execution report

**Ngày:** 08/12/2026 (Asia/Ho_Chi_Minh)

**Worktree:** `C:\Users\Lenovo\AppData\Local\Temp\SmartFarmDeadlineIntegration_20261207`

**Branch:** `integration/deadline-delivery`

**Baseline HEAD:** `febbf657e65c34b3dc4e1f74b6804b37633562d4`
**Verdict:** Software/build and clone rehearsal PASS; camera and soil physical validation BLOCKED/NOT VERIFIED; live DB migration NOT EXECUTED; actuator control NO-GO.

## 1. Firmware safety implementation

- Added an optional configurable GPIO output adapter with explicit pin/polarity checks and inactive-level latch before output mode. Example config stays `TelemetryOnly=true`, actuator disabled, wiring unverified, relay pin invalid, polarity unknown and runtime limit zero.
- Firmware compile-time constants keep both MQTT command intake and physical output disabled. No command topic was subscribed to, no ACK or command was published, and no physical output was operated.
- Command envelopes now require `expiresAtUtc`; Backend telemetry-only publisher serializes UTC-normalized `createdAtUtc` and `expiresAtUtc`.
- STOP is evaluated through the safe-off path before normal expiry/time checks. A STOP outside the trusted time window does not fall through to a misleading “no action” ACK.
- Persistent command-claim state now includes a last-STOP watermark and an untrusted-UTC latch. Tests simulate reconstruction of the safety core and reject a queued pre-STOP START after reboot. A failure to persist the watermark blocks later STARTs in that runtime.
- **Limitations:** Host fakes do not prove real ESP32 Preferences/NVS power-loss behavior, relay wiring, polarity, interlock sensor mapping or safe electrical boot behavior. Existing `claims-v1` NVS records with the old byte size fail closed; a future command-enabled build needs an explicitly reviewed storage recovery/provisioning procedure. STOP persistence failure across an actual power loss was not exercised. These limitations keep physical control at NO-GO.

## 2. Verification results

| Check | Result and evidence |
|---|---|
| Backend focused MQTT publisher tests | **PASS 6/6** (`MqttTelemetryOnlyTests`) |
| Native actuator safety host tests | **PASS**, 16 named routines; coordinator and independent QA each compiled and ran the final source, exit code 0 |
| Native command protocol host tests | **PASS**, 31 source assertions; coordinator and independent QA each compiled and ran the final source, exit code 0 |
| PlatformIO ESP32 DevKit build-only | **PASS**, independent latest-source rerun. RAM 48,816 / 327,680 bytes; flash 916,733 / 1,310,720 bytes |
| Compiler warnings | Native fixtures emit 6 and 3 C4996 `strcpy` warnings; builds and tests pass |
| Frontend | No frontend source changed. Historical Phase 3 baseline was 146/146 plus typecheck/build PASS; not rerun for this Phase 4 work |
| SQL integration suite | Not rerun in this phase; clone schema migration and data-preservation checks were performed separately |
| Browser MCP | Not run in Phase 4; previous Chrome bridge trust issue was not bypassed |
| MQTT / physical device | No live broker connection, publish, flash, relay or pump action |

See [host C++ report](PHASE4_HOST_CPP_TEST_REPORT.md) and [database rehearsal report](PHASE4_LIVE_DB_REHEARSAL_REPORT.md) for commands and detailed evidence. The QA agent independently reran both native executables and the PlatformIO build on the final source.

## 3. Database preflight and isolated rehearsal

- Read-only live identity: SQL Server LocalDB instance `LAPTOP-UKV16E8V\LOCALDB#C2E3266A`; database `SmartFarmMiniDb`, ONLINE.
- Live database remained at migration **#8 of 11**. Final read-only counts: 3 users, 3 devices, 25,531 sensor readings, 5 device commands and 50 refresh tokens. All five existing `START_PUMP` commands remained Pending. No migrations, schema/data writes, command changes or telemetry writer were performed on the live DB.
- Fresh backup used `COPY_ONLY, CHECKSUM`; `RESTORE VERIFYONLY`, `FILELISTONLY` and independent SHA-256 verification passed. Backup: `C:\Users\Lenovo\SmartFarmMiniDb_Phase4_20261208_a5c59b2c12a84d08a76d070b9cdcd57c.bak` (14,995,456 bytes; SHA-256 `F68BF7D92FDF682104CE7E29C7AF3ABD2594F2448CED0037700691A9393C93B1`).
- Backup restored to the uniquely named disposable clone `SmartFarmMiniDb_Phase4Clone_20261208_a5c59b2c12a84d08a76d070b9cdcd57c`; migrations #9–#11 were then applied to that clone only. It has 11/11 history records, no pending model changes, and DBCC integrity checks passed.
- Two-way `EXCEPT` comparisons found no changes to business rows in AspNetUsers, Devices, SensorReadings, DeviceCommands, RefreshTokens, IrrigationRules and IrrigationLogs. Clone retains all five Pending commands unchanged. Independent QA verified the live/clone state and backup evidence read-only.
- During rehearsal, migration #9 appeared on the clone before the expected guard. The LocalDB trace showed SQLCMD DDL but did not retain the originating batch text. A generated SQL attempt for #10–#11 then failed due same-batch column/index compilation and rolled back; that script was not retried. The clone was rechecked, then the exact remaining migrations were applied with EF Core pinned to the clone. Final state and chronology are documented in the detailed rehearsal report.

**Live deployment approval required:** `SmartFarmMiniDb` still needs a separately approved migration plan for records #9–#11. This report does not authorize or execute a live migration. The existing backup and rehearsal clone are preserved.

## 4. Camera and soil physical checkpoints

- Operator identified the connected serial port as **COM4** and confirmed it is the ESP32-CAM connection, then pressed RESET once as requested.
- COM4 had been enumerated as a USB serial adapter, but opening it for the 10-second read-only status capture failed with Windows `PermissionError(13): Access is denied`. No camera boot/status line or camera board revision was independently observed. No flash was attempted.
- Soil calibration still lacks measured dry-soil and moist-soil ADC samples. Do not use guessed or water-immersion values as calibration.
- The final presentation is [9-slide PDF](../output/pdf/SmartFarmMini_Phase4_Presentation_FINAL.pdf), generated from the editable [HTML deck](../docs/phase4-presentation.html). PDF has 9 pages at 960×540 pt; all pages were rendered and visually inspected. Six SVG diagrams and the requirement/evidence traceability matrix are in `docs/phase4-diagrams/` and `docs/phase4-evidence-traceability.md`.
- The academic report remains a draft: institution/student fields and rubric-specific formatting must be completed before submission. DOCX/PPTX generation was not available in this environment; HTML and rendered PDF are provided.

## 5. Git and artifacts

- Work remains isolated from the primary checkout on `integration/deadline-delivery`.
- Source/test commit created locally: `0015931` (`feat(firmware): add fail-closed actuator safety seam`). Reports and academic artifacts are included in the following local documentation commit. No push, pull request or merge was performed.
- `.ai/phase3-runtime-temp/`, `InstallationLog.txt`, the earlier non-final PDF and `tmp/` render/test intermediates remain local untracked/generated material and were excluded from the commits. Four compiler-generated object files were removed after the host test runs.
- No credentials were printed or added to the deliverables.

## 6. Remaining actions

1. For serial evidence, close any application currently holding COM4 and repeat a filtered read-only capture. Do not flash until the exact board/revision and approval scope are confirmed.
2. Collect at least 30 stable dry-soil and 30 stable moist-soil ADC readings before proposing calibration values.
3. Review/approve a separate maintenance plan before migrating `SmartFarmMiniDb`; current live database remains untouched.
4. Keep actuator command path and physical output disabled. A successful compile, host fake test, MQTT PUBACK or database command row is not evidence of pump operation.
5. Fill in academic identity fields and check the institution’s report/slide citation rubric.

**Final status:** `PHASE4_SOFTWARE_VERIFIED / CLONE_REHEARSAL_PASS / LIVE_DB_UNCHANGED / CAMERA_NOT_VERIFIED / SOIL_CALIBRATION_NOT_VERIFIED / ACTUATOR_CONTROL_NO_GO`.
