# Phase 4 — Camera and Soil Readiness

**Date:** 2026-12-07 (Asia/Saigon)
**Branch:** `integration/deadline-delivery`
**Scope:** source/configuration preparation only. No hardware, MQTT, or database was accessed.

## Camera firmware

Source: `firmware/esp32-camera`, PlatformIO environment `ai_thinker_esp32cam`. Current source exposes `/health`, `/snapshot.jpg`, and `/stream`; `/health` is readiness-only, while snapshot and stream require Bearer authentication. The MJPEG endpoint is bounded (default 60 seconds, hard maximum 120 seconds). The existing synthetic camera evidence from Phase 3 is not physical-camera evidence.

### Build-only and device discovery

From the integration checkout root in Windows PowerShell:

```powershell
Get-CimInstance Win32_SerialPort | Select-Object DeviceID,Name,PNPDeviceID
pio device list
Set-Location .\firmware\esp32-camera
if (Test-Path .\include\camera_secrets.h) { throw 'Local camera config exists; do not overwrite it.' }
Copy-Item .\include\camera_secrets.example.h .\include\camera_secrets.h
# Configure local ignored values in the editor; do not print them in a shell or report.
pio run -e ai_thinker_esp32cam
```

After a separately approved flash, using only the COM port identified by the operator:

```powershell
pio run -e ai_thinker_esp32cam -t upload --upload-port COMx
pio device monitor -p COMx -b 115200
```

Do not run upload now. First confirm the exact camera module/revision and pinout, USB-serial voltage, common ground, stable 5 V supply, and observed COM port. Keep the camera on a trusted private LAN; do not port-forward it or expose it publicly. Do not capture Wi-Fi credentials, bearer token, Authorization header, or private camera content in evidence. After an approved flash, physical acceptance must separately exercise readiness, authenticated and unauthenticated snapshot, JPEG bounds, bounded MJPEG streaming, timeout/offline behavior, Backend proxy, and authenticated Web preview.

**Status:** source/configuration path identified; physical board identity, COM, flash, LAN IP, endpoints, and Web integration are **NOT VERIFIED**.

## YL-69 / GPIO34 soil calibration

Source: `firmware/esp32-controller/telemetry/src/main.cpp`, `include/soil_moisture_calibration.h`, and `include/config.example.h`. Current implementation reads GPIO34, averages eight ADC conversions, and emits `YL-69 raw ADC diagnostic` while calibration endpoints are invalid. It only enqueues `SoilMoisture` when the local dry/wet endpoints pass validation. The example configuration uses invalid sentinel endpoints; no calibrated percentage should be inferred from current raw samples or synthetic dashboard fixtures.

### Capture procedure

1. Identify the ESP32 board and YL-69 module. With power off, verify the module AO voltage cannot exceed the board's GPIO34 input range (3.3 V maximum) and verify common ground. If voltage or wiring is uncertain, do not connect it.
2. Use the currently installed telemetry firmware only after the operator confirms its identity. Open Serial Monitor at 115200 baud and record raw diagnostic lines locally.
3. Collect at least 30 stable samples in representative dry soil and at least 30 in representative moist soil. Keep soil type, probe, depth, compaction, supply, and sampling setup constant; allow about five minutes per state at a 10-second reporting cycle.
4. Keep water away from the PCB; do not immerse the probe in water as a soil-moisture reference. If broker traffic must be avoided, use an isolated access point with no route to the MQTT broker. `TelemetryOnly=true` blocks command/ACK behavior, but telemetry may still publish when the broker is reachable.
5. Preserve local CSV columns: `condition,sample_index,recorded_at_local,adc_average,soil_type,probe_depth_cm,notes`. Do not include SSID, token, or camera/network secrets.
6. Analyze each set's min, max, mean, median, standard deviation, endpoint separation, polarity, overlap, and stability. Reject overlapping, drifting, or otherwise unstable samples; do not invent endpoints.
7. Only after the operator reviews and approves measured values should the ignored local configuration be changed. Build-only verification follows; flashing requires separate explicit approval. Then verify calibrated physical telemetry through MQTT, SQL, API/history, timestamp provenance, and SignalR before calling the integration accepted.

**Status:** raw-source behavior reviewed; no physical samples were collected; calibration endpoints and calibrated telemetry are **NOT VERIFIED**.

## Required operator actions

- Camera: report the board's exact model/revision and the COM port observed during plug/unplug identification. No flash is authorized by this readiness note.
- Soil: confirm safe AO/GPIO voltage and wiring, then collect the dry and moist sample sets only when the physical setup is ready. Report the CSV summary/statistics, not credentials.
- No camera or sensor step authorizes relay/pump wiring or activation. `ACTUATOR_CONTROL` remains **NO-GO**.
