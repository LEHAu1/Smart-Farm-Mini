# Phase 7 — ESP32 Telemetry Recovery Evidence

**Date:** 09/12/2026 (Asia/Saigon)

**Device:** `FARM-ESP32-001`

**Database:** `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38` (disposable clone)

## Runtime and safety

- `/health/ready`: `Ready`; database identity matched the named clone.
- EMQX Cloud: TLS port 8883, `Connected`; exact telemetry topic `smartfarm/device/FARM-ESP32-001/telemetry`, SUBACK `GrantedQoS1`.
- Device registration and telemetry readiness: true. Database reported `IsOnline=1`.
- Command creation: disabled. Command dispatch: disabled. ACK subscription: disabled. No command was created or published; no actuator was operated.

## Natural telemetry and persistence

Three consecutive ten-second telemetry cycles were independently queried from SQL Server LocalDB using read-only SELECTs:

| RecordedAtUtc | AirTemperature | AirHumidity | WaterLevel |
|---|---:|---:|---:|
| 2026-12-09 06:49:50 UTC | 25.60 °C | 60.90% | 100% |
| 2026-12-09 06:50:00 UTC | 25.60 °C | 60.90% | 100% |
| 2026-12-09 06:50:10 UTC | 25.60 °C | 60.80% | 100% |

Their `ReceivedAtUtc` values increased within each cycle. Separate SQL polling samples showed LastSeen advancing from `06:52:01.6889962Z` to `06:52:11.9867020Z` to `06:52:22.3363182Z`. Later SQL and REST checks also agreed: REST returned HTTP 200 for the `06:59:51Z` sample (`25.0 °C`, `62.4%`, `100%`), and SQL stored the next cycle at `07:00:01Z` with `25.00 °C`, `62.40%`, `100.00%`; device LastSeen advanced to `07:00:02.2086581Z`.

## Browser verification

- Browser MCP showed the sensor page in Online / realtime state. Without reloading, humidity changed from `61.3%` to `61.4%` during a 12-second observation.
- Dashboard showed current AirTemperature, AirHumidity, binary “Đủ nước” status, and SignalR Connected.
- Device Detail showed `FARM-ESP32-001`, `Online (MQTT)`, and a recently advancing Last Seen timestamp.

![Dashboard after ESP32 reconnect](demo-evidence/phase7-telemetry-recovered-dashboard-20261209.jpg)

![Device detail after ESP32 reconnect](demo-evidence/phase7-telemetry-recovered-device-detail-20261209.jpg)

## Scope and outstanding security action

**GO** for the agreed telemetry-only and synthetic Screen Capture demo. This is not evidence of ESP32-CAM physical video, calibrated soil moisture, pump/relay operation, or automatic irrigation. Automatic irrigation remains dry-run only; actuator control remains NO-GO.

Test credential security closure remains **NOT VERIFIED**: rotate the test account password whose value appeared in a browser snapshot before reusing that account. The specific exposed JWT was not individually inspected or invalidated. Do not publish a PR until the credential incident is closed and remote publication is approved.

## Later closeout observation — 09/12/2026

At 07:23:14 UTC, Backend health still reported Ready on the exact disposable clone with MQTT Connected, telemetryReady true, command creation/dispatch disabled, and acknowledgement subscription disabled. A read-only SQL query showed the latest received sample at 07:11:18.289 UTC and `IsOnline=false`; Browser Device Detail also showed Offline with Last Seen 14:11:18 local time. The operator reported that the phone supplying network/hotspot had run out of battery. That is the operator-reported explanation, not an independently measured root cause. This later observation does not invalidate the measured reconnect acceptance above. Check live status before recording; use the screenshot below only as a dated offline fallback.

![Device Detail at package closeout showing Offline and the last-seen time](demo-evidence/phase7-device-detail-offline-closeout-20261209.jpg)
