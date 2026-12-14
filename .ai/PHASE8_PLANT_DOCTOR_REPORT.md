# Smart Farm Mini — Phase 8 Plant Doctor report

**Updated:** 2026-12-12, Asia/Ho_Chi_Minh
**Branch candidate:** `codex/phase8-release-candidate`; Phase 7/security integration merge completed locally as `594218a7d26561e1b89b6d8097a3ebbf64c5dea0`. Phase 8 implementation and evidence are in the subsequent local commit recorded in the recovery checkpoint.
**Local synthetic demo:** CONDITIONAL GO. **Real-plant diagnosis:** NO-GO. **Public exposure:** NO-GO.

## Implementation and safety

- Local Ollama only at `127.0.0.1:11434`; `qwen3-vl:2b-instruct-q4_K_M`, digest `afc393e3572c07db0bc84aa460d928a16c75f3fbb9ca9e0dccc4fbd2dafb573e`.
- Inference is limited to one active call with no queue; scan/chat have an in-memory per-account token bucket; timeout 240 s; image input capped at 5 MiB; model response capped at 32 KiB and structured fields are bounded.
- Endpoints authenticate and use authenticated owner scoping. Snapshot storage is private/outside the web root and path-bound to generated IDs. No recommendation calls an actuator.
- Model input is delimited/JSON-quoted and IDs are constrained, but this does not prove prompt-injection resistance or source entailment.

## Actual model measurements

Host: RTX 3050 Laptop, 6,144 MiB VRAM, 11.71 GiB RAM. Ollama 0.40.22; model reported 100% GPU. Observations: cold standalone 183.13 s; warm standalone 9.51 s; warm app sample 3.806 s; v9 app sample 14.016 s. Earlier loaded GPU use was about 3,352 MiB; a prior active-stack observation had 1.60 GiB available RAM. These are small point samples, not a controlled reliability, peak-RAM or throughput benchmark. See `.ai/PHASE8_AI_BENCHMARK_REPORT.md`.

## Image and RAG evaluation

12 distinct CC-licensed Commons photos were used: five healthy/ordinary plant images, four symptom-visible tomato leaves, two non-plant negatives, and one blurred foliage image. The manifest, licenses and hashes are in `docs/qa/evidence/phase8-real-image-20261212/manifest.json`. In the v8 run, 13 scans were marked uncertain, with duration 2.761–14.323 s and mean 5.058 s. The v9 repeat took 14.016 s.

The model sometimes recognized visible spots and rejected non-plant controls, but generated unsupported scene and possible-disease details. Browser chat repeated an unverified scene detail and cited all retrieved sources. Validation checks that citation IDs were supplied, not that the source semantically supports each claim. No disease accuracy claim is justified. Real-image/RAG acceptance is **FAIL / NO-GO**.

## Browser MCP and persistence

Actual Chrome Browser MCP exercised login, Dashboard, profile/camera/snapshot selection, manual scan, history, chat, alert resolution and reload persistence on a disposable fixture. Foreign-owner scan access returned 404. Current recovery Browser MCP called `POST /api/Auth/logout-all` (200; two sessions revoked); SQL then showed zero active refresh sessions for that test account. The runtime was deliberately stopped; no post-stop page reload is claimed as a successful check.

## Test evidence

- Latest full Backend: 379 passed, 31 skipped, 0 failed.
- New authenticated logout-all controller and isolated SQL scope/idempotence tests: 2/2 passed.
- Frontend baseline: 175/175; typecheck and production build passed; large Sylva bundle warning remains.
- WebAPI NuGet audit: no vulnerable packages in the current sources.

## Remaining limitations

- Semantic evidence grounding and prompt-injection resistance are not established.
- Resource controls are process-local; no distributed public-use budget is implemented.
- Real diagnosis quality, representative samples, peak memory, long-duration stability and public HTTPS were not verified.
- Console is not cleanly accepted: a WebGL shader error and separate Google OAuth origin error were observed.
- Current acceptance DB is a test fixture, not a sanitized public database.

**Use only as a supervised local educational demo with uncertainty visible. Do not expose this Plant Doctor publicly or use its output as a confirmed diagnosis.**
