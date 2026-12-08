# Phase 7 Test and Acceptance Summary

**Date:** 08/12/2026 (Asia/Saigon)
**Tested source revision:** `f2afda4a6621c06f1492e6bcbcd6954a62121000`.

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

Independent builds emitted six and three `C4996 strcpy` deprecation warnings; all four build/executable exit codes were `0`. No standalone TRX or native stdout log was retained; binaries stayed in Temp and were not committed. Independent QA also reviewed both launchers, clone identity/health, command safety, a non-printing staged-text/DOCX secret scan, the 24-page US Letter report, and all 10 presentation slides. Every report page and slide was visually reviewed via rendered contact sheets.

## Browser and live clone evidence

- Browser MCP authenticated test owner on Frontend port 5173. Dashboard and device detail showed `FARM-ESP32-001`, Online, AirTemperature 30.0 °C, AirHumidity about 79%, WaterLevel “Đủ nước”, SoilMoisture “Chưa hiệu chuẩn”, and WaterTemperature “Chưa tích hợp”.
- SignalR displayed Connected. Dashboard values refreshed from the isolated SQL-backed runtime.
- CSV export produced 293 AirTemperature rows. Headers were `timestampUtc,value,minValue,maxValue,sampleCount,unit`; all 293 timestamp/value/unit tuples matched SQL. The downloaded file is retained in the operator’s Downloads folder and is not added to Git.
- Screen Capture preview, changed plant content, upload (HTTP 201), gallery persistence after reload, and Stop were exercised. Two `SCREEN_CAPTURE` snapshots remained in the clone. After Stop, the video track was `ended`, `video.srcObject` was cleared, and the UI returned to the inactive state. The native Chrome toolbar indicator could not be observed through page DOM.
- The camera remains synthetic, Offline, and unlinked to the physical device. Screen Capture is a user-selected browser source, not ESP32-CAM footage.
- One dry-run irrigation evaluation was recorded as blocked by missing/stale soil calibration, with no command created. The test rule was disabled after evaluation.
- Five historical Pending commands were preserved; no command was created or published.

## Security and remaining observations

- Diagnostics code review found no application logger configured to emit passwords, authorization headers, access/refresh tokens, MQTT passwords, or camera bearer tokens.
- One test bearer token had previously appeared in tool output. JWT access lifetime is 15 minutes, but the specific token’s `exp` was not checked and it was not individually invalidated. Token-specific expiration is **NOT VERIFIED**; do not reuse it.
- Google sign-in continues to return 403 because the local origin is not on the configured Google client allow-list. This is separate from username/password login.
- Browser console history contains a 403 Google Identity/FedCM error and a cross-origin font request from the embedded scene. Older console entries also include connection failures from a time when Backend 5218 was stopped. These did not prevent the current telemetry view, but they remain visible technical issues.
- No live migration, physical camera flash, soil calibration, MQTT command, relay or pump operation occurred.
