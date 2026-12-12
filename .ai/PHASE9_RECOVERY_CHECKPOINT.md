# Phase 9 recovery checkpoint

**Date:** 2026-12-12 (Asia/Ho_Chi_Minh)
**Branch:** `codex/phase9-release-hardening`
**Accepted Phase 8 HEAD:** `3e8461e92499957c20be0f0a28ee3edafcda3486`
**Accepted integration merge:** `594218a7d26561e1b89b6d8097a3ebbf64c5dea0`

## Baseline and preserved state

- Phase 8 completion commit is the accepted base. Phase 9 work is isolated on this new local branch.
- Tracked working tree was clean at branch creation. Existing untracked artifacts remain preserved and untouched: `actuator_safety_core_tests.obj`, `command_protocol_tests.obj`, `firmware/esp32-camera/.vscode/`, and `firmware/esp32-controller/SmartFarmMini/`.
- Phase 8 evidence and limitations are retained in `.ai/PHASE8_FINAL_ACCEPTANCE_REPORT.md`, `.ai/PHASE8_DEPLOYMENT_RUNBOOK.md`, and `.ai/PHASE8_INDEPENDENT_QA_REPORT.md`.
- No remote publication, public DNS/tunnel, live database, firmware, MQTT command, or actuator action is authorized or performed in this phase.

## Phase 9 work ownership

- AI grounding: constrained visual observation, deterministic evidence fusion, controlled knowledge mapping, and Release B server-side disable.
- Security/fallback: public request/security limits, headers and UI gating for the safe fallback.
- Release operations: dedicated sanitized database procedure, process-owned launcher/rollback, CI and Cloudflare preparation only.
- Coordinator: integrate, review, run serialized verification, request independent QA, maintain release gates and final report.

## Hard release gates

- Release A is blocked unless reviewed real-image/holdout evaluation demonstrates no critical unsupported diagnosis, fabricated telemetry or unsupported actionable treatment.
- Release B must block AI image/chat APIs server-side and hide the corresponding UI actions while preserving the accepted telemetry/dashboard paths.
- Public exposure remains blocked until independent security/launcher/database/browser verification passes and the operator explicitly authorizes DNS or tunnel activation.
- Live databases, firmware, MQTT command paths and physical actuators remain out of scope. `ACTUATOR_CONTROL: NO-GO`.

## Current status

- Full Backend regression: **390 passed, 31 skipped, 0 failed** (`%TEMP%\SmartFarmPhase9TestResults\Phase9FullBackend.trx`). Full Frontend: **185 passed** across 33 files; typecheck/build PASS (large Sylva chunk warning). Current package audit: WebAPI has no vulnerable packages; `npm audit --audit-level=high` reports zero vulnerabilities.
- Pinned EF CLI 10.0.16 reports no pending model changes.
- Independent focused QA: Backend security/AI/registration **12/12**, proxy **1/1**, PowerShell 5.1 parse **4/4**; no P0 found. Public blockers remain.
- Guarded initializer created only `SmartFarmMini_Phase9_Demo_6C12A4F9` on the verified LocalDB instance. It has 21 tables and 13 exact migrations. One demo user/device were created through the normal API on loopback bootstrap with MQTT/commands/ACK/AI disabled; the password was rotated and stored as user-scoped DPAPI outside the repository. The device is explicitly synthetic and remains offline. Nine synthetic readings (3 each of sensor types 2, 3, 5) were added by a guarded transaction; `DeviceCommands`, Plant Doctor scan/chat history remain empty. `DBCC CHECKDB` returned clean. Independent QA confirmed exact DB identity/migration count and reviewed the seed wrapper/SQL. The wrapper includes exact LocalDB logical owner/state/pipe plus dynamic SQL-server identity, exact DB guard, repeat-abort semantics, and `-WhatIf` was verified.
- Ollama 0.40.22 and local model `qwen3-vl:2b-instruct-q4_K_M` were present. One local real-image inference sample measured 17.753 s client / 17.103 s Ollama total (load 12.547 s); post-run GPU sample was 3189 MiB on 6 GiB VRAM. Peak system RAM and independent semantic scoring were not measured; Release A remains NO-GO.
- Immutable build, Release B startup, Browser MCP and external deployment remain pending. No public exposure, DNS/tunnel, live DB, MQTT or hardware action occurred.
- Do not mark any public release gate PASS based on plans or local parsing/unit tests alone.
