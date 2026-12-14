# Phase 4 — Host C++ Safety Test Report

**Final status: PASS for both host test executables on the final Phase 4 source revision, independently rerun.**

## Scope and isolation

- Isolated checkout: `C:\Users\Lenovo\AppData\Local\Temp\SmartFarmDeadlineIntegration_20261207`
- Branch / baseline HEAD observed: `integration/deadline-delivery` / `febbf657e65c34b3dc4e1f74b6804b37633562d4`
- Tests: `firmware/esp32-controller/telemetry/tests/actuator_safety_core_tests.cpp` and `command_protocol_tests.cpp`.
- Final runs include persistent STOP watermark/latch across simulated SafetyCore reconstruction, rejection of queued pre-STOP START after timeout/reconstruction, STOP persistence failure fail-closed behavior, and expired/untrusted STOP handling. I did not edit source.
- Tests used host fake output/storage objects only. No database, MQTT broker, ESP32, pump, or relay was accessed.

## Compiler setup

- Microsoft C/C++ Optimizing Compiler **19.44.35207** (x64).
- Windows SDK/UCRT **10.0.19041.0**, installed at `D:\Windows Kits\10` using the authorized Visual Studio Installer `modify --add Microsoft.VisualStudio.Component.Windows10SDK.19041` operation.
- Build Tools instance: `D:\ProgramData\Microsoft Visual Studio\2022\BuildTools`; `VsDevCmd.bat` initialized the x64 environment. The initial `vswhere` query mistakenly selected the separate SSMS installation path; using the Build Tools path resolved the host test rerun.

## Commands and results

Both were compiled with `/nologo /std:c++17 /EHsc /W4` after invoking `VsDevCmd.bat -arch=x64 -host_arch=x64 -winsdk=10.0.19041.0 -no_logo`.

| Executable | Source test inventory | Build | Run results | Warnings |
|---|---:|---:|---|---|
| `actuator_safety_core_tests.cpp` | 16 named test functions called by `main()` | PASS, exit 0 | Local run: exit 0; independent QA rerun: exit 0 | 6 C4996 `strcpy` warnings |
| `command_protocol_tests.cpp` | 31 `assert` expressions in one `main()` | PASS, exit 0 | Local run: exit 0; independent QA rerun: exit 0 | 3 C4996 `strcpy` warnings |

No assertion summary framework is used; counts above describe source-level test functions/assertions. All assertions completed without abort on both final-source runs.

## Iteration notes

Earlier runs against intermediate source revisions failed first at the queued-start-after-timeout assertion and then at a duplicate-command fixture assertion. The implementation agent corrected the fixture to include valid `expiresAtEpoch`, then added persisted STOP-state and reboot regression coverage. The final source was compiled/run by both the coordinator and independent QA; both executables exited 0.

## Remaining technical note

The builds emit C4996 warnings for `strcpy` in test fixtures. They do not fail compilation or execution and were not changed as part of this host test assignment. The host fake verifies the command-state store contract, not actual ESP32 Preferences/NVS power-loss behavior. Existing old-size `claims-v1` blobs fail closed on load; any future command-enabled build would require an explicitly reviewed storage recovery/provisioning procedure. Physical outputs and MQTT command intake remain compile-time locked off.
