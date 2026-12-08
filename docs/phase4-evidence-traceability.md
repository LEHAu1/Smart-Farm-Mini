# Phase 4 — Requirement and Evidence Traceability

Evidence is separated by source/runtime scope. A software test or synthetic fixture is not treated as physical-device acceptance.

| ID | Requirement / capability | Implementation evidence | Verification evidence | Status / limitation |
|---|---|---|---|---|
| R-01 | Account authentication and owner-scoped resources | `backend/SmartFarm.WebAPI`; auth and ownership services | Phase 3 Browser MCP acceptance on disposable fixture; backend regression report | Software PASS; no claim about external OAuth, which has a separate origin/configuration limitation |
| R-02 | Telemetry ingestion and persistence | `firmware/esp32-controller/telemetry`; MQTT handler; `SensorReadings` | Historical HIL evidence for DHT11 and float switch; database and frontend regression evidence | Historical physical telemetry PASS; Phase 3 browser readings are synthetic |
| R-03 | Dashboard and realtime updates | React dashboard; SignalR hub | HIL checkpoint and authenticated Browser MCP on isolated fixture | Software/runtime evidence is scoped to the cited checkpoint; not a new Phase 4 physical run |
| R-04 | Sensor history and aggregates | sensor APIs and dashboard components | Backend/API and frontend tests recorded in project reports | Software PASS; soil calibration and water temperature remain unverified/not implemented |
| R-05 | Alert lifecycle and owner isolation | alert service/API/UI | Sprint 4 automated tests and Phase 3 synthetic Browser MCP acceptance | Software PASS; screenshot records synthetic alert data |
| R-06 | Camera monitoring | camera API, proxy, test provider, ESP32-CAM reference firmware | Targeted backend/frontend tests and PlatformIO build-only result | Software reference PASS; camera board/COM/flash/endpoints not verified |
| R-07 | Manual irrigation safety workflow | bounded command/session logic, interlocks and disabled configuration | source/unit/SQL integration evidence, as cited in reports | Software workflow only; creation/dispatch remain disabled; physical actuator NO-GO |
| R-08 | Automatic irrigation evaluation | rule evaluator, dry-run worker/history | migration and regression evidence on isolated fixtures | Dry-run software only; no physical calibrated inputs or actuator operation |
| R-09 | Portable actuator safety state machine | `actuator_safety_core.h` and host test source | Host executable report pending compiler completion; ESP32 compile is not a substitute | Not accepted until native executable tests pass; output remains disabled |
| R-10 | Live database migration compatibility | 11 EF migrations | current Phase 4 preflight/backup/clone rehearsal report | Live DB must remain unchanged; any migration approval is a separate gate |

## Evidence labels

- **Physical/HIL:** direct sensor/device activity observed on hardware.
- **Runtime software:** browser/API/runtime verification against an isolated service/database.
- **Synthetic:** seeded or generated fixture data, explicitly not sensor telemetry.
- **Build-only:** compiler produced a firmware binary; no upload or hardware proof.
- **Source-only:** code or configuration reviewed without executing the behavior.

For every submitted screenshot or result, include the revision, date, environment, source of data, and whether it is physical, synthetic, dry-run, or build-only.
