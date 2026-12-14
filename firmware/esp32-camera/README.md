# Smart Farm Mini — ESP32-CAM reference firmware

This PlatformIO project is a software reference for the **AI Thinker ESP32-CAM with OV2640**. It provides an authenticated JPEG snapshot and bounded MJPEG endpoint for a backend camera provider. It is independent of `firmware/esp32-controller/telemetry` and does not use MQTT.

## Current scope and limits

- Build environment: `ai_thinker_esp32cam` (`esp32cam`, Arduino framework).
- `GET /health` reports only readiness and Wi-Fi/camera state after valid local configuration. It does not return credentials or camera identifiers. With placeholder configuration, firmware starts no network services.
- `GET /snapshot.jpg` returns one `image/jpeg` frame.
- `GET /stream` returns a chunked `multipart/x-mixed-replace` MJPEG stream. The synchronous HTTP server processes one request at a time; streaming is capped at 120 seconds even if local configuration requests a longer duration (default 60 seconds), then closes so the camera can serve other requests.
- Snapshot and stream requests require `Authorization: Bearer <camera token>`. Tokens are never logged.
- The camera serves HTTP, not TLS. Keep it on a trusted isolated LAN and let the authenticated Backend proxy the stream. Do not expose the camera port to the Internet or configure router port forwarding. Use a unique, long random token.
- This firmware sends no image to MQTT and does not write images to SQL or SD. Backend storage and retention are handled separately.
- Configuration placeholders intentionally prevent Wi-Fi/camera startup. A successful compile does not prove the board, sensor, wiring, or network works. Physical camera validation is deferred to Sprint 5B.

## Private configuration

Copy the template to the ignored local header, then replace every placeholder locally:

```powershell
Copy-Item .\include\camera_secrets.example.h .\include\camera_secrets.h
```

`include/camera_secrets.h` is ignored by this project. It contains Wi-Fi SSID/password and the bearer token; never commit it or paste its contents into logs/reports. The firmware refuses to start networking if values are missing, contain `REPLACE_WITH_`, or the token is shorter than 32 characters.

## Build only

Install PlatformIO Core and the Espressif32 platform if they are not already installed, then run:

```powershell
platformio run -e ai_thinker_esp32cam
```

This is build-only. Do **not** run `platformio run -t upload` without separate operator approval and confirmed hardware identity.

## Board pin mapping

The source uses the conventional AI Thinker OV2640 mapping:

| Signal | GPIO |
|---|---:|
| PWDN / RESET | 32 / not connected |
| XCLK / SIOD / SIOC | 0 / 26 / 27 |
| Y2–Y9 | 5, 18, 19, 21, 36, 39, 34, 35 |
| VSYNC / HREF / PCLK | 25 / 23 / 22 |

Verify the exact board revision and pinout before connecting hardware. The MicroSD slot is not used by this reference. GPIO4 is not driven, so the flash LED is not activated.

## Power and programming precautions

- Use a regulated 5 V supply sized for the ESP32-CAM's Wi-Fi and camera current peaks; do not power it from a USB-to-serial adapter's 3.3 V pin.
- Confirm the module's 5 V/GND polarity and common ground before applying power. Stop if the board or wiring becomes hot or unstable.
- Programming typically requires a USB-to-serial adapter, shared GND, adapter TX → board U0R, adapter RX → board U0T, and GPIO0 held to GND during reset/upload. Remove the GPIO0 jumper and reset for normal boot.
- ESP32-CAM boards may have different regulator, PSRAM, and camera revisions. Follow the board vendor's instructions; this document does not certify the user's physical module.

## Backend integration contract

Configure an operator-managed provider entry in the Backend. Do not accept or persist an arbitrary camera URL from a user. Pin the backend's outbound destination to the exact allowlisted private IP and use the same bearer token in its secret store. The Backend should proxy these endpoints rather than return the upstream URL to the browser.

| Request | Success | Other responses |
|---|---|---|
| `GET /health` | `200 application/json`, `{ready,wifiConnected,cameraReady}` | `503` when Wi-Fi is disconnected or camera unavailable (placeholder configuration starts no HTTP server) |
| `GET /snapshot.jpg` | `200 image/jpeg`, one JPEG frame, no-store | `401` unauthenticated; `503` unavailable; `413` frame over 256 KiB |
| `GET /stream` | `200 multipart/x-mixed-replace; boundary=frame` with HTTP chunked transfer | `401` unauthenticated; `503` unavailable |

All camera endpoints are LAN-only. Health is intentionally minimal and unauthenticated for backend readiness probes; network policy must still prevent public access. Snapshot and stream must include the bearer token. The backend must enforce its own authentication and owner checks, disable redirects, apply timeouts/response-size limits, and release the upstream request when its client disconnects.

## Sprint 5B hardware acceptance checklist

1. Confirm the physical module is AI Thinker ESP32-CAM with OV2640 and inspect its board revision/pinout.
2. Prepare local ignored configuration and a unique long camera token; configure an exact private-IP allowlist and token in Backend secrets.
3. Build and review the firmware artifact; obtain separate approval before flashing.
4. On an isolated LAN, verify `/health`, authorized and unauthorized `/snapshot.jpg`, and the bounded `/stream`; confirm no credentials appear in serial output.
5. Disconnect/reconnect Wi-Fi and verify readiness recovers; test stream cancellation and bounded resource release.
6. Through the authenticated Backend and Browser UI, test owner isolation, live view, snapshot storage/retrieval, refresh, and offline/retry behavior.
7. Confirm no camera port is publicly reachable, no MQTT image/command traffic occurs, and irrigation controls remain disabled.

**Physical camera verified:** NO. **Firmware flash performed:** NO.
