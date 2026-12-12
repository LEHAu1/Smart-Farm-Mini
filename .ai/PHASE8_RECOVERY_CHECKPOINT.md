# Phase 8 recovery checkpoint — WIP

**State:** WIP / not an accepted release. This checkpoint preserves work recovered from the interrupted Phase 8 execution.

## Repository

- Branch at checkpoint: `feature/camera-monitoring`
- Parent HEAD: `a747ad4daf9a79b988de541a1a96172f975617e9`
- The four pre-existing untracked items remain untouched: two `.obj` files and the two firmware directories.
- The accepted security commit `81cfde6` is not an ancestor of this branch. The current source already carries its relevant `global.json`, Identity EF and EF SqlServer 10.0.16 configuration; this WIP aligns JwtBearer/OpenApi and applies the currently patched cryptography dependency as well. The Phase 7 lineage still needs controlled integration.

## Recovered WIP changes

- Sanitized request logging that records method, path, status and duration without query strings, headers or bodies; ASP.NET request-start logging for the token-bearing category is filtered.
- Exception logs omit exception messages and stack details; development responses no longer return exception detail strings.
- Per-account scan/chat rate limiting, with a three-request token bucket per minute and no queue.
- A 20-active-profile quota enforced under a transaction-owned SQL application lock per account, to serialize concurrent creators across instances.
- JSON-quoted untrusted model inputs, explicit prompt-injection boundary instructions, a bounded 120-second Ollama keep-alive, and the measured low-memory Qwen3-VL 2B model as default.
- JwtBearer, OpenAPI, PKCS and Microsoft.Bcl.Cryptography 10.0.16 references.
- Regression tests for sanitized logging, rate-limit partitioning, HTTPS metadata policy, prompt input delimitation and quota behavior.

## Evidence at checkpoint

- Isolated SDK: `D:\Tools\SmartFarmDotNet10_1016\dotnet.exe`, SDK 10.0.405, Microsoft.AspNetCore.App and Microsoft.NETCore.App 10.0.16. Authenticode signature on `dotnet.exe` reports a valid Microsoft signer.
- Focused backend tests: 32 passed, 0 failed. One additional profile-create success test was added after this run and remains unverified.
- NuGet vulnerability audit: no vulnerable packages in WebAPI or UnitTests after pinning `Microsoft.Bcl.Cryptography` to 10.0.16. The audit before that pin found the high-severity GHSA-jhxf-6qff-p2jg on 10.0.2.
- No database, Browser E2E, real-image evaluation, local production rehearsal or deployment activation has been performed in this recovery segment.
- No commit/push, live database, firmware, actuator, DNS or tunnel operation has occurred.

## Remaining verification

Build and rerun focused tests after the latest edits; run the opt-in migration/quota concurrency fixture; audit the integrated migration and model snapshot; test request-log redaction and rate limiting in the integrated runtime; perform authorized real-image and Browser MCP acceptance; build and rehearse local production startup/shutdown/rollback; complete independent QA. Public exposure remains gated by explicit approval and all required acceptance checks.
