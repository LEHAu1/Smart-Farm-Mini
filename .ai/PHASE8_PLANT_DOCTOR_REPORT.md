# Smart Farm Mini — Phase 8 Plant Doctor Execution Report

**Ngày:** 12/12/2026
**Branch:** `feature/camera-monitoring`
**Implementation baseline:** `30ae374653973d8fd993bb3bf61845deb54c7ace`
**Verdict:** **CONDITIONAL GO** for local synthetic-data demo; **NO-GO** for real-plant diagnosis, public deployment, live DB, firmware, or actuator use.

## Changes completed in this execution

- Added a shared Application-layer `LocalModelUnavailableException` contract and sanitized inference logging. Logs contain only fixed rejection reasons or exception type; prompts, images, model output, tokens, and credentials are not logged.
- Revised Ollama prompt/schema to `plant-doctor-v8`: source and telemetry citation IDs are constrained to IDs in the request; citation arrays are forced empty when that evidence type is absent. Server-side validation remains authoritative.
- Bounded inference to one concurrent request, 5 MiB input image, 32 KiB Ollama response, 512 generated tokens, 240-second internal timeout and 245-second HttpClient timeout. An incomplete trailing fragment is trimmed to the last terminal punctuation; a summary over 500 characters, a response with no complete sentence, or `done_reason=length` is rejected as inconclusive.
- Kept Ollama fixed to `127.0.0.1:11434`, redirects/proxy disabled, model selected through the existing allowlist, and no actuator path.
- Added tests for schema bounds, request-specific citation enums, absent-evidence limits, truncation, incomplete summaries, and sanitized response handling.

## Measured execution

| Check | Result | Evidence |
|---|---|---|
| Host | **PASS** | NVIDIA RTX 3050 Laptop, 6144 MiB VRAM; 11.71 GiB RAM. Available RAM was 1.60 GiB while runtime/model were active. |
| Ollama/model | **PASS** | Official Ollama CLI 0.40.22; `qwen3-vl:2b-instruct-q4_K_M`, about 2.0 GB, loaded with GPU processor reported as 100% GPU. |
| Actual inference benchmark | **PASS WITH LIMIT** | Cold standalone image inference: 183.13 s; warm standalone: 9.51 s. Warm app inference recorded 3.806 s in SQL. Observed GPU use was about 3038 MiB of 6144 MiB. Prior combined warm inference working-set peak was about 1239.7 MiB. Cold startup is slow; the 240 s bound covers the measured cold result but leaves limited time margin. |
| Backend runtime isolation | **PASS** | `/health/ready`: exact DB `SmartFarmMini_CameraTest_a6beab6ac3f048c8a0b9a7caef0a0121`; DB Ready; MQTT Disabled; command create/dispatch false; ACK subscription false. |
| Browser manual scan, final v8 | **PASS** | Actual Browser MCP click returned and displayed the latest scan. SQL stored status `Uncertain`, confidence `0.50`, `IsUncertain=1`, 385-character complete summary, model tag `qwen3-vl:2b-instruct-q4_K_M`, revision `plant-doctor-v8`, duration `3806 ms`; citation and telemetry arrays were empty because this fixture had no recent telemetry. |
| Browser chat, v8 | **PASS WITH LIMIT** | Actual UI submission returned a cautious uncertain answer; SQL stored the user/assistant pair and four allowed source IDs (`psu-diagnosis`, `psu-overview`, `umn-light`, `umn-watering`). No token or prompt was included in this report. Semantic entailment is not automatically proven by ID validation. |
| Refresh persistence | **PASS** | After Browser MCP reload, selecting the profile/camera restored the v8 scan text from the API/database. |
| Rejected scans | **PASS SAFE FALLBACK** | Earlier attempts were persisted as inconclusive when a stale snapshot file was missing, model output lacked a complete sentence, or the model returned evidence IDs absent from its request. These historical fixture records were not edited or deleted. Latest v8 is the successful result. |
| Focused backend tests | **PASS** | Latest Release filtered PlantDoctor test run: 22 passed, 0 failed, 0 skipped. Release build completed as part of `dotnet test`. |
| Backend publish artifact | **PASS, local only** | `dotnet publish -c Release --no-restore` produced 54 files and `SmartFarm.WebAPI.dll` under `%TEMP%\SmartFarmPhase8Publish_cb4a57ded84b4954b81d36279b4a1843`. The published app was not started. |
| Frontend deployment build | **PASS WITH WARNING** | `npm run build` passed typecheck and Vite 8.3.5 production build (2240 modules). Existing large chunk warning remains: `SylvaLivingWorldScene` about 892 kB. |
| Migration/rollback | **PASS** | Disposable LocalDB fixture `SmartFarmMini_CameraTest_955082678529484e85c89959a130160c`: migrate → rollback → reapply, TRX 1/1 passed. Independent read-only check found the expected 10 migration records and four Plant Doctor tables/indexes. |
| Independent source QA | **PASS, source-only** | Reviewer confirmed loopback/allowlist, bounded logging, evidence guards and no actuator route. Reviewer did not rerun tests, browser, inference, or database. Test execution above was observed directly in this run. |
| Browser console | **PARTIAL** | Browser MCP reported failed network resources after reload. App rendered and the persisted scan remained available; console-clean status is not verified. |

## Database and safety boundaries

- Browser E2E database: `SmartFarmMini_CameraTest_a6beab6ac3f048c8a0b9a7caef0a0121` only. Migration/rollback fixture: `SmartFarmMini_CameraTest_955082678529484e85c89959a130160c` only.
- Both databases are disposable LocalDB fixtures. No `SmartFarmMiniDb`, older E2E database, or live database was accessed.
- Health checks confirmed MQTT disabled and command creation, command dispatch, and ACK subscription disabled.
- The image was generated by the test-only synthetic camera. It is not a photograph and cannot support claims about a real plant.
- No public endpoint, firmware, physical camera, relay, pump, or actuator was used. No migration ran outside the disposable migration fixture.

## Security note

During the first local Backend startup, ASP.NET Information-level request logging included a SignalR query parameter in transient process output. It contained a short-lived access token for the disposable test account; its value is intentionally omitted here. The Browser MCP logout completed, and a post-logout check confirmed both access- and refresh-token entries were absent from session storage. The Backend was stopped. Subsequent acceptance runs used a process-local `Logging:LogLevel:Default=Warning` override. Stateless access-token invalidation was not independently verified, so treat the token as potentially valid until its expiry; the Backend is stopped and the token was scoped to the disposable local test account/database. This finding blocks public exposure until the token lifetime has elapsed or invalidation is independently confirmed.

## Remaining limits and blockers

1. **No real-plant evidence:** synthetic image and synthetic account/device only; plant diagnosis on a real photo remains unverified.
2. **Source semantics:** IDs are allowlisted and persisted, but a semantic source-entailment review is still human work. In one chat the model said no source was supplied despite storing allowed source IDs; do not present citation enforcement as proof of entailment.
3. **Inference variability:** several calls correctly fell back to inconclusive; strict guards must remain. The successful v8 scan is one actual result, not a reliability-rate claim.
4. **Host headroom:** 1.60 GiB RAM was free with the local stack active; avoid concurrent model-heavy work. Cold image inference took 183.13 seconds.
5. **Browser resources:** reload emitted `ERR_FAILED` resource errors; functional page and persisted result worked, but clean-console acceptance is outstanding.
6. **Public deployment:** not performed. Only a local Backend package and Frontend build were prepared; no hosting target, domain, tunnel, or public endpoint was configured. Ollama must remain loopback-only.

## Regression and QA scope

- Latest changed-code test scope: Plant Doctor focused tests, **22/22 PASS**.
- No frontend source changed in this follow-up; frontend full suite/build was not rerun.
- Earlier Phase 8 baseline remains: backend 266 passed/21 skipped and frontend 140 passed with typecheck/build passed, before this narrow inference hardening.
- Current code was independently reviewed for safety boundaries. Independent rerun of the latest 22 tests is not available; do not claim independent test-run PASS.

## Conclusion

**CONDITIONAL GO** only for a supervised, local demonstration using synthetic image/profile data, preloaded local model, and the disposable database. Keep results explicitly uncertain and educational.
**NO-GO** for production use, real-plant diagnosis claims, public deployment, live migration, or any physical control.
