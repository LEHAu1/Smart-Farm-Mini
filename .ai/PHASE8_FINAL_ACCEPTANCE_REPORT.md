# Smart Farm Mini — Phase 8 final acceptance

**Date:** 2026-12-12 (Asia/Ho_Chi_Minh)
**Candidate:** `codex/phase8-release-candidate`; local merge and Phase 8 completion commits are recorded in the recovery checkpoint.
**No remote publication or public exposure occurred.**

## Executive verdicts

| Area | Verdict | Evidence / limitation |
|---|---|---|
| Source readiness | **CONDITIONAL GO — local candidate** | Backend 379/31 and frontend 175/175 evidence; Phase 7/security integration merge is complete locally, followed by a separate Phase 8 commit. |
| Patched runtime/security logging | **PASS for tested local scope** | .NET/ASP.NET Core 10.0.16, SDK 10.0.405, no vulnerable WebAPI packages in current audit; sanitized request logging tests. |
| Test account refresh-session closure | **PASS** | Browser logout-all 200, 2 refresh sessions revoked; SQL and independent reviewer found 0 active for same account. Obsolete browser autofill may remain. |
| Local AI runtime | **CONDITIONAL GO** | Real Ollama inference works; cold 183.13 s, warm observations 9.51 s / application samples 3.806 s and 14.016 s. Insufficient samples for reliability/peak RAM. |
| Real-image diagnosis and RAG grounding | **NO-GO** | Unsupported scene/disease details; citation ID membership is not semantic entailment. |
| Disposable DB/migration | **PASS for tested fixtures** | Full chain migration, rollback/reapply and scoped session revocation tested on unique LocalDB clones. Acceptance DB remains test data. |
| Browser local workflows | **PASS for recorded flows, PARTIAL console** | Browser MCP login, scan, chat, persistence, cross-owner rejection and logout-all. WebGL shader/OAuth issues remain; last reload after intentional shutdown was not a live-runtime test. |
| Local production-shaped rehearsal | **CONDITIONAL GO** | Loopback Backend/proxy/Ollama, same-origin proxy and denied debug/health paths verified; process recovery/retention limitations remain. |
| Public demo | **BLOCKED / NO-GO** | No sanitized public DB, AI grounding failure, public abuse limits, process hardening, domain/DNS/tunnel/HTTPS/external E2E. Requires later explicit approval for exposure. |
| Actuators | **NO-GO** | Command creation/dispatch/ACK/MQTT disabled; automatic irrigation dry-run only. |

## Tests and runtime evidence

- Full Backend: **379 passed, 31 skipped, 0 failed**. TRX: `%TEMP%\SmartFarmPhase8TestResults\Phase8FinalBackend.trx`.
- Auth session endpoint and LocalDB scope test: **2/2 passed**, including a freshly migrated unique disposable DB. TRX: `%TEMP%\SmartFarmPhase8TestResults\Phase8SessionRevocation.trx`.
- Frontend: **175/175 passed**, typecheck/build passed on the Phase 8 source baseline; Sylva scene bundle-size warning remains.
- `SmartFarm.WebAPI` vulnerability audit: no vulnerable packages from current NuGet sources.
- Frontend `npm audit --audit-level=high`: **0 vulnerabilities**.
- No GitHub Actions run was triggered or inspected. The local workflow now includes the Frontend dependency audit; secret scanning, migration drift in CI and immutable publish/rollback artifacts still need CI review.
- EF model-drift command reports no model changes since the last migration. The installed EF CLI is 10.0.13 and emits an older-than-runtime 10.0.16 warning; it was not upgraded because no toolchain upgrade was authorized or needed for this check.
- The guarded local startup verified the exact Phase 8 LocalDB identity, expected migrations, loopback Ollama/model digest, command-create/dispatch false, MQTT/ACK disabled, production bundle same-origin markers, SPA routes, proxy CORS and hidden health/Swagger/OpenAPI routes.
- Browser MCP exercised persisted Plant Doctor scan/chat and owner isolation. Existing failures in WebGL and separate Google OAuth configuration mean console-clean and OAuth acceptance are not claimed.

## Evidence limitations

The image test corpus has documented CC licenses and hashes; it is small and is not a representative diagnostic benchmark. Host memory figures are point observations, not peak measurements. RAG citations are syntactically allowlisted but not semantically validated. Raster screenshots in the candidate range were visually inspected; PDFs and DOCX were not OCR-scanned, so binary-document secret review is incomplete. No real plant accuracy, hostile prompt compliance, public exposure, external TLS, DNS, domain ownership, firmware or physical control is verified.

## Final delivery status

- Local implementation/test package: **CONDITIONAL GO**; local merge and Phase 8 completion commit are complete. This is not remote publication approval.
- Public deployment: **NO-GO** until all release blockers above are resolved and the operator separately approves DNS/tunnel activation.
- Required operator follow-up: remove the obsolete saved autofill entry from Chrome Password Manager. No password/token should be sent in chat.
