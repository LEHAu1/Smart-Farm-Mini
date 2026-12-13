# Phase 9 — AI grounding remediation and safe fallback

**Status:** Release A (model-based visual assessment/chat) **NO-GO**. Release B server-side disable is implemented and its focused controller tests pass; public release remains subject to independent integration QA.

## Evidence reviewed

- Reused `.ai/PHASE8_RAG_GROUNDING_REPORT.md`, `.ai/PHASE8_REAL_PLANT_EVALUATION_REPORT.md` and `docs/qa/evidence/phase8-real-image-20261212/manifest.json`.
- The earlier evaluation used 12 distinct CC-licensed Commons images (healthy, symptom-visible, non-plant and low-quality groups), plus a repeated scan. The sample is small and has no independent holdout. It is not a disease-accuracy benchmark.
- Observed failures: unsupported scene details and disease-related language; chat repeated an unverified scene statement and cited all retrieved references. Existing checks validate citation ID membership, not semantic entailment.
- Telemetry rules already keep soil-moisture calibration unknown and treat WaterLevel as binary telemetry, not a verified physical safety interlock. This change does not alter those rules.

## Release decision and implementation

Because the existing evidence fails grounding acceptance, model-generated visual assessment and free-form Plant Doctor chat now default to disabled at the authenticated API controller boundary. The defaults are fail-closed in `PlantDoctorReleaseOptions` and `appsettings.json`:

- `PlantDoctor:Release:EnableImageAssessment=false`
- `PlantDoctor:Release:EnableChat=false`

When disabled, authenticated scan requests return HTTP 503 with `PLANT_DOCTOR_IMAGE_DISABLED`; chat requests return HTTP 503 with `PLANT_DOCTOR_CHAT_DISABLED`. The controller rejects before calling the service, reading a snapshot, querying telemetry, persisting a scan/chat message or invoking Ollama. Profile CRUD, existing scan/chat history and alerts remain available. The feature flags can be explicitly enabled for a controlled local evaluation using the corresponding `PlantDoctor__Release__...` environment variables; they are not enabled by default.

This is a safe fallback, not a successful AI remediation. No prompt-only retuning, larger model upgrade, new image claims or unsupported treatment guidance is presented as a fix. Release A remains blocked pending constrained visual-observation extraction, deterministic evidence fusion, reviewed knowledge mapping and an independent holdout evaluation with no critical unsupported actionable claims.

## Verification

- Focused backend test filter `FullyQualifiedName~PlantDoctorReleaseFallbackTests`: **3/3 passed** on the pinned .NET SDK 10.0.405 / .NET runtime 10.0.16.
- Tests verify image scan and chat each return their distinct 503 problem response under default options, and that profile reads remain available. Strict mocks verify disabled endpoints do not call the service.
- No actual Ollama inference was rerun because the safe fallback does not invoke the model. No live database, MQTT, firmware or hardware was used.

## Remaining gates

- Independent QA must verify the flags are false in the release launcher and frontend controls are hidden/disabled consistently.
- Do not enable Release A until a manually reviewed holdout set includes the required negative, stale/missing telemetry and adversarial cases, with structured observation validity, abstention, unsupported claims, citation entailment, latency and peak memory recorded.
- Release B may retain deterministic, explicitly telemetry-based advisory functionality only if separately reviewed; this patch does not create a new advisory feature.
