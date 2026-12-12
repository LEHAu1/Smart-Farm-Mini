# Phase 8 real-image evaluation evidence — 2026-12-12

The test used **12 distinct CC-licensed Commons JPEGs** in a temporary local directory: five healthy/ordinary plants, four symptom-visible tomato leaves, two non-plant controls (dog and mountain), and one blurred foliage image. One symptom image was scanned twice, producing 13 pre-fix scans. No source image files or machine-local paths are committed; `manifest.json` records titles, licenses, source pages, byte sizes and SHA-256 hashes for the 12 used images. Credits and license details are on each Commons source page.

## Runtime and database evidence

- Backend and UI used only `SmartFarmMini_Phase8_LocalDemo_20261212_A5EB08FF`, the same isolated disposable fixture. A separate disposable migration test DB was used only for migration apply/rollback/reapply.
- The original 13-photo run used `plant-doctor-v8`: 13 scans over 12 snapshots, 13/13 marked uncertain; duration 2,761–14,323 ms, mean 5,058 ms (SQL aggregate). It included healthy, symptom-visible, low-quality and non-plant controls. The model often recognized visible spots and rejected dog/mountain controls, but this is not diagnostic-accuracy evidence.
- The one real-image rerun after the prompt v9 change is in SQL with model `qwen3-vl:2b-instruct-q4_K_M`, revision `plant-doctor-v9`, status `Uncertain`, confidence 0.70, duration 14,016 ms. It described a tomato leaf with brown spots but also generated scene details that are not independently grounded by the record. The answer remained uncertain; unsupported scene/disease wording means evidence-grounding acceptance **FAIL**.
- Browser MCP exercised fresh login, dashboard, profile selection, authorized camera/snapshot selection, scan history, chat, alert resolution, reload persistence, and a cross-owner profile scan request. Foreign profile scans returned 404. Chat used the latest scan context after the service fix, but still repeated an unverified outdoor-setting statement and cited all four retrieved references. Citation ID validation does not establish that a citation entails a claim.
- Browser post-reload local resource audit found no failed same-origin API, SignalR, asset, or missing-font requests. Google OAuth continues to report its separate disallowed-origin error and was not used.

## Resource observations

- Host GPU: NVIDIA RTX 3050 Laptop GPU, 6,144 MiB VRAM. One earlier real inference reported Qwen3-VL 2B occupying about 2,002 MiB model VRAM and total GPU use about 3,352 MiB while loaded. After Ollama keep-alive unloaded the model, the latest observation was 170 MiB GPU used and 1.88 GiB RAM free of 11.71 GiB; these are unloaded/idle figures, not peak inference measurements.
- Inference latency on the 13-photo run was 2.761–14.323 seconds, mean 5.058 seconds; the v9 repeat took 14.016 seconds. No concurrent inference/build benchmark was run.

## Verdict

- Structured output, uncertainty flag, bounded latency and test-database persistence: **PASS for observed cases**.
- Real-image diagnosis or semantic citation grounding: **NO-GO**. Results are educational hints only; disease diagnosis accuracy was not established.
- Public release: **NO-GO**. No DNS/tunnel/public endpoint was activated or tested; separate approval is still required.

The corpus images remain in the temporary operator machine directory; this evidence package does not redistribute them.
