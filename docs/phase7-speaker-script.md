# Seven-Minute Smart Farm Mini Demo Script

**Preparation:** Use the isolated Phase 6 clone only. Start through `.ai/Start_Phase7_Demo.ps1` when its disk and port preflight passes. Never display secrets, login fields, desktop notifications, or hidden terminals. Keep command creation, dispatch, and ACK subscription disabled.

| Time | Screen / action | Talk track |
|---|---|---|
| 0:00–0:35 | Title | “Smart Farm Mini demonstrates an observable IoT telemetry path and a safety-first software workflow.” State that the demo database is a disposable clone. |
| 0:35–1:10 | Dashboard | Point out API, MQTT, and SignalR health. Explain the selected device and the last update time. |
| 1:10–2:00 | Device detail | Recovery acceptance on 09/12/2026 verified FARM-ESP32-001 Online and three consecutive samples. Check Online/fresh LastSeen immediately before presenting live values; a later closeout read saw it Offline at `2026-12-09T07:11:18.2873217Z` while the operator's phone-provided network was unavailable. If still Offline, use dated evidence and label values historical. WaterLevel is a switch state. |
| 2:00–2:45 | Sensors/history | Select a valid time range and export AirTemperature CSV. Explain UTC timestamps, units, and that the 646 exported rows were compared with SQL. Soil export remains unavailable because calibration samples are missing. |
| 2:45–3:25 | Alerts | Show alert list/summary and explain detection, acknowledgement, and recovery as software behavior. Do not imply there is an active alert if the page says none. |
| 3:25–4:10 | Screen Capture camera page | Show the “TEST ONLY” synthetic camera label. Start screen share only after the operator chooses the local plant demo tab. Change the plant source, capture once, show gallery persistence, then click Stop and verify the UI is inactive. Say this is browser capture, not ESP32-CAM footage. |
| 4:10–5:00 | Irrigation history | Show the dry-run evaluation. Explain it was blocked because soil input is uncalibrated/stale and created zero commands. Keep the physical pump/relay disabled. |
| 5:00–5:45 | Architecture | Trace ESP32 → EMQX TLS → Backend → SQL → SignalR/React. Explain message IDs, UTC timestamps, persistence, and realtime delivery. |
| 5:45–6:30 | Validation | Summarize Backend 332 passed, Frontend 157 passed, typecheck/build, clone migration rehearsal, native host tests, and the 646-row CSV comparison. Distinguish software tests from physical hardware acceptance. |
| 6:30–7:00 | Limitations and close | Soil calibration and physical ESP32-CAM are not verified; automatic irrigation is dry-run only; pump/relay control is NO-GO. Live database migration remains a separate approval decision. |

## Offline fallback

If any service fails its startup check, do not bypass the launcher or point it at another database. Present `docs/demo-evidence/phase7-dashboard-telemetry.jpg`, `phase7-device-telemetry.jpg`, and `phase7-camera-gallery.jpg` with the explicit label “captured evidence, not a live run.” Use the local report/PDF and CSV test summary. Do not fabricate live status.
