# Phase 7 — Operator-Assisted Video Recording Checklist

The video file has not been created. Use this checklist if a screen recorder is available on the presentation laptop. The seven-minute speaking order is in [`phase7-speaker-script.md`](phase7-speaker-script.md).

## Before recording

- [ ] Use the release worktree and start the demo only with `.ai/Start_Phase7_Demo.ps1` in Windows PowerShell 5.1.
- [ ] Confirm the launcher reports success and `/health/ready` shows the exact Phase 6 disposable clone, MQTT telemetry subscription, and command creation/dispatch/ACK disabled.
- [ ] Confirm the current device state and timestamp immediately before recording. Recovery acceptance passed on 09/12/2026 with three consecutive telemetry cycles; a later closeout SQL read observed Offline, LastSeen `2026-12-09T07:11:18.2873217Z`. Operator reported the phone-provided network was unavailable because the phone battery ran out. If it is not currently Online with a fresh LastSeen, say the values are historical and use the labeled dated screenshots; do not call them live.
- [ ] Close unrelated tabs and hide notifications, terminals, credentials, tokens, and browser autofill fields before starting the recorder.
- [ ] Do not start recording on a login form containing a password. Authenticate first, then begin capture at the dashboard.
- [ ] Choose a recorder already available on the laptop. Do not install new software or change system privacy settings during the deadline session.

## Seven-minute capture

- [ ] 0:00–0:35 — title and scope; state that the database is a disposable clone.
- [ ] 0:35–1:10 — dashboard health; distinguish Broker Connected from device Online.
- [ ] 1:10–2:00 — device detail and latest timestamp; describe live values only after confirming Online and fresh LastSeen; otherwise use the labeled recovery evidence and call values historical.
- [ ] 2:00–2:45 — sensor history and CSV; identify timestamps/units and explain soil calibration is pending.
- [ ] 2:45–3:25 — alerts; describe only items visibly present.
- [ ] 3:25–4:10 — Screen Capture page; select only the tab titled “Smart Farm | Local Plant Photo Demo” in Chrome’s native picker. Confirm the visible TEST ONLY label. Capture one image, show the gallery, then click Stop sharing and verify the preview is inactive. This is synthetic browser content, not ESP32-CAM footage.
- [ ] 4:10–5:00 — irrigation history and dry-run-only status; do not create or send commands.
- [ ] 5:00–5:45 — architecture diagram.
- [ ] 5:45–6:30 — test summary, clearly separating automated/software evidence from physical-device verification.
- [ ] 6:30–7:00 — limitations and close: camera hardware and soil calibration unverified; pump/relay control NO-GO.

## Stop and preserve

- [ ] Stop the recording and inspect the saved file locally; do not upload or publish it without separate approval.
- [ ] Confirm Screen Capture is stopped and its video element has no active stream.
- [ ] Run `.ai/Stop_Phase7_Demo.ps1`; confirm it stops only manifest-owned processes and frees ports 5218, 5173, and 5293.
- [ ] Preserve the disposable database, D: snapshot storage, screenshots, report, and generated PDFs. Do not delete or migrate databases.

## If recording or live services fail

- Stop the live portion and use `docs/demo-evidence/phase7-telemetry-recovered-dashboard-20261209.jpg`, `phase7-telemetry-recovered-device-detail-20261209.jpg`, and `phase7-device-detail-offline-closeout-20261209.jpg`, clearly labeled with their capture date rather than as a current live run.
- Never bypass the launcher, switch to `SmartFarmMiniDb` or another database, publish an MQTT command, flash firmware, or activate an actuator.
