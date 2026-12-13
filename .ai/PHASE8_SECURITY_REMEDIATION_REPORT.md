# Phase 8 security remediation and closure

**Date:** 2026-12-12 (Asia/Ho_Chi_Minh)
**Scope:** Local Phase 8 disposable acceptance environment only.

## Results

- **Sanitized request logging — PASS:** custom middleware records HTTP method, path, status and duration only. It omits query values, headers, bodies, exception text and stack traces. ASP.NET hosting request-start logging is filtered to avoid SignalR `access_token` query capture. Synthetic redaction tests are included in backend tests.
- **Patched runtime/dependencies — PASS:** isolated SDK 10.0.405; ASP.NET Core and .NET runtime 10.0.16. Current NuGet vulnerability audits for `SmartFarm.WebAPI` and `SmartFarm.UnitTests` report no vulnerable packages; `npm audit --audit-level=high` reports zero Frontend vulnerabilities. No global SDK/path changes were made.
- **Plant Doctor authorization/resource isolation — PASS for code and tested cases:** controller requires authentication; owner identity is derived from the authenticated claim; service/repository queries are owner scoped. Cross-owner scan returned 404 in Browser MCP. Image and response sizes, local model tag, inference timeout and queue/concurrency are bounded. Ollama endpoint is fixed to loopback.
- **Prompt/citation grounding — BLOCKED for public use:** JSON delimiting and allowed citation IDs are mitigations only. They do not prove resistance to prompt injection or semantic entailment. Real-image evaluation observed unsupported scene/disease details.
- **Credential incident — CLOSED for the affected disposable test account, with local cleanup outstanding:** supported password rotation had been performed earlier; the exposed access JWT was expired. This execution added authenticated `POST /api/Auth/logout-all`, called it in the Browser session (HTTP 200; 2 active refresh sessions revoked), and a guarded read-only SQL aggregate against the same disposable database showed 0 active and 4 revoked refresh rows for that account. No token, password or hash was emitted. The browser may retain an obsolete autofill entry; remove it from Chrome Password Manager. No production account was involved.

## Verification

- Full backend regression: **379 passed, 31 skipped, 0 failed** (TRX: `%TEMP%\SmartFarmPhase8TestResults\Phase8FinalBackend.trx`).
- New logout-all controller and isolated LocalDB migration/session-scope tests: **2/2 passed** (TRX: `%TEMP%\SmartFarmPhase8TestResults\Phase8SessionRevocation.trx`). Fixture retained: `SmartFarmMini_SessionRevoke_1124e21f953c41348821170e6e8b0e3e`.
- Independent security reviewer confirmed the endpoint’s account scoping, reran focused tests and verified active sessions are zero in the disposable fixture. No live DB was accessed.

## Limits

Access JWTs remain stateless until expiry; this incident JWT was already expired. The new endpoint revokes refresh sessions for the authenticated account and does not claim to invalidate access JWTs immediately. Rate limiting and inference concurrency are process local, not a distributed public-abuse control. Public security readiness remains **NO-GO** pending grounding, deployment controls and a sanitized public dataset.
