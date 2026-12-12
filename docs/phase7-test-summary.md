# Phase 7 Test and Acceptance Summary

**Automated source-test date:** 08/12/2026 (Asia/Saigon); **runtime closeout:** 09/12/2026
**Tested source revision:** `f2afda4a6621c06f1492e6bcbcd6954a62121000`.

**Post-reconnect runtime acceptance:** 09/12/2026 — `FARM-ESP32-001` Online; consecutive telemetry, SQL persistence, REST parity, and SignalR dashboard updates PASS on the isolated Phase 6 clone. See [telemetry recovery evidence](phase7-telemetry-recovery-evidence.md).

## Automated regression

| Suite | Result | Scope |
|---|---|---|
| Backend unit suite | 332 passed, 27 skipped, 0 failed | Release candidate; opt-in SQL tests are not represented by the skipped count |
| Frontend unit suite | 157/157 passed | Workers capped at 4 to avoid resource-related flakiness |
| Frontend typecheck | PASS | Same tested source revision |
| Frontend production build | PASS | Existing bundle-size advisory remains |
| SQL / migration rehearsal | PASS | Restored disposable clone only; 12 migrations, no model drift, second update no-op, DBCC checks and data-preservation checks passed |
| PlatformIO telemetry firmware | PASS, build-only | `esp32dev`; no flashing |
| PlatformIO camera firmware | PASS, build-only | `ai_thinker_esp32cam`; no flashing and no physical camera acceptance claimed |
| Native actuator-safety host tests | PASS | MSVC 19.44.35230.0 x64; executable exit code 0; six `C4996` `strcpy` warnings |
| Native command-protocol host tests | PASS | MSVC 19.44.35230.0 x64; executable exit code 0; three `C4996` warnings |

The native tests were run from `C:\Users\Lenovo\AppData\Local\Temp\SmartFarmDeadlineIntegration_20261207\firmware\esp32-controller\telemetry` after initializing MSVC with:

```bat
call "D:\ProgramData\Microsoft Visual Studio\2022\BuildTools\Common7\Tools\VsDevCmd.bat" -arch=x64 -host_arch=x64 -winsdk=10.0.19041.0 -no_logo
```

Compiler: `Microsoft (R) C/C++ Optimizing Compiler Version 19.44.35230 for x64`, toolset directory `14.44.35207`, Windows SDK `10.0.19041.0`.

```bat
cl /nologo /std:c++17 /EHsc /W4 /Fe:"C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7NativeTests_20261208\actuator_safety_core_tests.exe" tests\actuator_safety_core_tests.cpp
C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7NativeTests_20261208\actuator_safety_core_tests.exe
cl /nologo /std:c++17 /EHsc /W4 /Fe:"C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7NativeTests_20261208\command_protocol_tests.exe" tests\command_protocol_tests.cpp
C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7NativeTests_20261208\command_protocol_tests.exe
```

Both developer compile commands and both executable runs exited `0`. The actuator-safety test build emitted six C4996 `strcpy` deprecation warnings; the protocol test build emitted three.

Independent QA reran both executables from a fresh Temp directory using MSVC 19.44.35230.0 x64 and the same SDK. Its build commands also exited `0`:

```bat
cl /nologo /std:c++17 /EHsc /W4 /Fe:"C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7IndependentQA_f10764af8a0f4c8bb0bceabe5b5c571d\actuator_safety_core_tests.exe" /Fo:"C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7IndependentQA_f10764af8a0f4c8bb0bceabe5b5c571d\actuator_safety_core_tests.obj" tests\actuator_safety_core_tests.cpp
C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7IndependentQA_f10764af8a0f4c8bb0bceabe5b5c571d\actuator_safety_core_tests.exe
cl /nologo /std:c++17 /EHsc /W4 /Fe:"C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7IndependentQA_f10764af8a0f4c8bb0bceabe5b5c571d\command_protocol_tests.exe" /Fo:"C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7IndependentQA_f10764af8a0f4c8bb0bceabe5b5c571d\command_protocol_tests.obj" tests\command_protocol_tests.cpp
C:\Users\Lenovo\AppData\Local\Temp\SmartFarmPhase7IndependentQA_f10764af8a0f4c8bb0bceabe5b5c571d\command_protocol_tests.exe
```

Independent builds emitted six and three `C4996 strcpy` deprecation warnings; all four build/executable exit codes were `0`. No standalone TRX or native stdout log was retained; binaries stayed in Temp and were not committed. Independent QA reviewed both launchers, clone identity/health, command safety, a non-printing staged-text/DOCX secret scan, the prior 24-page US Letter report, and all 10 presentation slides. For this refreshed edition, the academic report is 19 pages; root reviewed all 19 page thumbnails and all 10 updated slide thumbnails. Independent QA was not rerun on this documentation-only refresh.

## Browser and live clone evidence

- Browser MCP authenticated test owner on Frontend port 5173. Dashboard and device detail showed `FARM-ESP32-001`, Online, AirTemperature 30.0 °C, AirHumidity about 79%, WaterLevel “Đủ nước”, SoilMoisture “Chưa hiệu chuẩn”, and WaterTemperature “Chưa tích hợp”.
- SignalR displayed Connected. Dashboard values refreshed from the isolated SQL-backed runtime.
- Earlier CSV run produced 293 AirTemperature rows, all matching SQL. The later final export contained 646 rows and all 646 timestamp/value/unit tuples matched SQL; the downloaded CSV remains in the operator’s Downloads folder and is not added to Git.
- Screen Capture preview, changed plant content, upload (HTTP 201), gallery persistence after reload, and Stop were exercised. Two `SCREEN_CAPTURE` snapshots remained in the clone. After Stop, the video track was `ended`, `video.srcObject` was cleared, and the UI returned to the inactive state. The native Chrome toolbar indicator could not be observed through page DOM.
- The camera remains synthetic, Offline, and unlinked to the physical device. Screen Capture is a user-selected browser source, not ESP32-CAM footage.
- One dry-run irrigation evaluation was recorded as blocked by missing/stale soil calibration, with no command created. The test rule was disabled after evaluation.
- Five historical Pending commands were preserved; no command was created or published.

## Post-reconnect telemetry evidence — 09/12/2026

The earlier statement that the device was Offline is a historical snapshot from the first clean-start closeout. After the operator reconnected the controller, final acceptance was rerun against the same disposable clone only.

- Health was Ready for `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38`; EMQX TLS/8883 Connected; the exact device telemetry topic had `GrantedQoS1`; command creation, dispatch, and ACK subscription were disabled.
- SQL reported `FARM-ESP32-001` Online. Three consecutive `LastSeenAtUtc` samples advanced at `06:52:01.688Z`, `06:52:11.986Z`, and `06:52:22.336Z`; all three natural cycles stored AirTemperature, AirHumidity, and WaterLevel.
- Latest SQL state at `07:00:02.208Z`: `25.00 °C`, `62.40%`, WaterLevel `100%`. REST `sensors/latest` returned HTTP 200 and the same values from the immediately preceding ten-second sample at `06:59:51Z`.
- Browser MCP Sensors view changed AirHumidity from `61.3%` to `61.4%` during a 12-second wait without page reload. Dashboard then showed `25.1 °C`, `61.6%`, “Đủ nước”; Device Detail showed Online and a recently advancing Last Seen timestamp.
- Updated Browser MCP screenshots: [Dashboard](demo-evidence/phase7-telemetry-recovered-dashboard-20261209.jpg) and [Device Detail](demo-evidence/phase7-telemetry-recovered-device-detail-20261209.jpg). They contain no credential fields.
- Telemetry-only demo verdict: **GO** for the agreed scope. This does not verify physical ESP32-CAM, calibrated soil moisture, or actuator behavior. Command creation/dispatch remain disabled; automatic irrigation remains dry-run only.
- Later closeout query at `2026-12-09T07:23:14Z` still reached the exact clone and found the latest device row at `07:11:18.287Z`, but `IsOnline=false`. The operator reported the phone providing network/hotspot had run out of battery; this explanation was not independently measured. Recovery acceptance remains PASS for its measured window; check current device status immediately before live recording.

## Security and remaining observations

- Diagnostics code review found no application logger configured to emit passwords, authorization headers, access/refresh tokens, MQTT passwords, or camera bearer tokens.
- A test password and bearer token appeared in tool output. The affected account could not be identified reliably, so no account password was changed and no other account was reset. Supported change-password requires the current password; no password-reset or revoke-all endpoint was found. JWT access lifetime is 15 minutes, but the specific token’s `exp` was not checked and it was not individually invalidated. Security closure is **BLOCKED**; token-specific expiration is **NOT VERIFIED**. Do not reuse the exposed credential.
- Google sign-in continues to return 403 because the local origin is not on the configured Google client allow-list. This is separate from username/password login.
- Browser console history contains a 403 Google Identity/FedCM error and a cross-origin font request from the embedded scene. Older console entries also include connection failures from a time when Backend 5218 was stopped. These did not prevent the current telemetry view, but they remain visible technical issues.
- No live migration, physical camera flash, soil calibration, MQTT command, relay or pump operation occurred.

## Final release closure — 09/12/2026

- Startup launcher ran twice successfully under Windows PowerShell 5.1. Between runs, shutdown stopped exactly three recorded launcher-owned processes and ports 5218/5173/5293 were confirmed free. The final launcher fixes wait for full Backend readiness and remove the unsupported Vite 8 `--cacheDir` CLI flag; the shutdown manifest now accepts new fields on PowerShell 5.1.
- Final health is Ready on the exact disposable clone with 12 migrations; EMQX TLS 8883 Connected, telemetry SUBACK GrantedQoS1, and command creation/dispatch/ACK remain disabled. Frontend root, `/dashboard`, and the plant demo source return HTTP 200. ASPNETCORE_TEMP and private snapshot storage are configured on D:.
- Historical first-closeout snapshot: Browser MCP verified fresh test-account registration/login and `/api/Auth/me` 200, Dashboard rendering, logout and protected-route redirect. The separate owner session then showed `FARM-ESP32-001` Offline and readings stale. That snapshot is superseded by the post-reconnect acceptance below; it is not the final telemetry result.
- A newly downloaded AirTemperature CSV contained 646 rows; timestamps, values and units matched 646 SQL rows exactly. One approved Screen Capture produced a gallery item, taking the clone count to four; after Stop, the video element had no attached stream/tracks. The selected content was the labeled synthetic plant demo, not physical camera footage.
- The test account username `phase7qa20261209` was created only in the disposable clone, verified EmailConfirmed and not locked out; its temporary password was generated in page memory and cleared from session storage after login. A different previously autofilled test password appeared in a Browser MCP snapshot during logout; the evidence does not identify its account unambiguously, and its value was not reused. No password rotation or refresh-session revocation is verified.
- Candidate secret-pattern scan found no JWT, private key, or literal credential assignment. The specific previously exposed JWT's `exp` remains unverified and it was not individually invalidated. No push, PR, CI, live migration, firmware flash, command publication, or actuator activity occurred.
