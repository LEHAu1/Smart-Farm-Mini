# Smart Farm Mini — Phase 7 Requirement Traceability

**Evidence date:** 08/12/2026 (Asia/Saigon)
**Candidate source:** `f2afda4a6621c06f1492e6bcbcd6954a62121000`
**Test worktree:** `integration/deadline-delivery`, with documentation-only commit `238ee84191f05db2a01c7a82bf4688bdbb63e99` on top. No application source changed after the tested source revision.

| ID | Requirement / expected behavior | Implementation | Phase 7 evidence | Status / boundary |
|---|---|---|---|---|
| REQ-01 | Authenticated users access only their own resources | ASP.NET Identity/JWT and owner-scoped APIs | Prior acceptance and current authenticated Browser MCP run | PASS for tested user/device/camera paths; not a penetration test |
| REQ-02 | Register devices and view latest readings | Devices API, telemetry persistence, sensor dashboard | Device detail page for `FARM-ESP32-001`; current readings and Online state visible | PASS on isolated Phase 6 database |
| REQ-03 | ESP32 telemetry reaches SQL and web clients | MQTT TLS subscriber → message handler → SQL → SignalR | Current runtime health showed EMQX Connected, telemetry GrantedQoS1; physical readings observed in SQL and Dashboard | PASS for telemetry-only path |
| REQ-04 | Export sensor history with units and timestamps | Sensor history CSV export | Browser downloaded 293 AirTemperature rows; all 293 timestamp/value/unit tuples matched clone SQL | PASS; soil export is unavailable while uncalibrated |
| REQ-05 | Explain binary WaterLevel correctly | Float-switch telemetry mapped to binary state | Dashboard/device detail showed “Đủ nước”; prior HIL transition was conditionally accepted | PASS with binary semantics; not a continuous percentage |
| REQ-06 | Screen Capture can preview, upload, and persist a demo image | Browser `getDisplayMedia` UI and authenticated snapshot API | Native picker preview; content changed; upload HTTP 201; two gallery items persisted after reload; Stop left tracks `ended`, `srcObject` cleared, inactive UI restored | PASS for browser software demo; Chrome toolbar indicator was outside page DOM and not independently observed |
| REQ-07 | Distinguish browser capture from hardware camera | Synthetic provider and capture-source labels | Camera record remained `synthetic-test`, Offline, and unlinked to a device; UI labels Screen Capture as demo | PASS for distinction; physical ESP32-CAM is deferred/not verified |
| REQ-08 | Automatic irrigation evaluates safely without actuating | Dry-run evaluator and auditable evaluation history | One isolated dry-run evaluation was saved; decision Blocked by uncalibrated/stale soil input; `CommandCreated=0`; rule disabled after test | PASS for one dry-run evaluation only; automatic watering is not operational |
| REQ-09 | Fail closed for commands | Command creation, dispatch, and ACK subscription disabled | Runtime health reported all three false; five historical Pending commands unchanged; no MQTT commands published | PASS for tested runtime; actuator operation remains NO-GO |
| REQ-10 | Apply current migrations to a clean/reconciled schema | EF Core migrations #1–#12 | Rehearsed on restored disposable clone: 12 history rows, no pending model changes, second update no-op, DBCC checks passed, business data preserved | PASS for clone rehearsal; SmartFarmMiniDb was not migrated in Phase 7 |
| REQ-11 | SoilMoisture represents calibrated relative moisture | GPIO34 ADC calibration requiring real dry/wet reference samples | UI shows “Chưa hiệu chuẩn”; operator previously could not collect dry calibration samples | NOT VERIFIED; do not interpret raw ADC as percent |
| REQ-12 | Physical ESP32-CAM produces authenticated image/stream | ESP32-CAM firmware/hardware | Board/COM4 history has no verified boot/stream; no flash was performed | DEFERRED / NOT VERIFIED |
| REQ-13 | Physical pump/relay control behaves safely | Firmware output, wiring, interlocks, hardware ACK | Host tests pass; physical wiring/interlock/output and pump actuation are not verified | NO-GO; do not operate |
| REQ-14 | Release demo starts repeatably on the verified clone | Phase 7 PowerShell scripts | Scripts verify exact clone name, 12 migrations, disk thresholds, ports, health flags; run aborted safely because port 5218 was already occupied | Scripts PASS review; clean startup execution NOT VERIFIED while existing process owns the port |

## Evidence files

- `docs/demo-evidence/phase7-dashboard-telemetry.jpg`
- `docs/demo-evidence/phase7-device-telemetry.jpg`
- `docs/demo-evidence/phase7-camera-gallery.jpg`
- `docs/phase7-test-summary.md`
- `.ai/SMARTFARM_PHASE7_FINAL_ACCEPTANCE_REPORT.md`
