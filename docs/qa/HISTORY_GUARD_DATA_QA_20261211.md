# Independent guard and data QA — history date fix

2026-12-11, Asia/Saigon. Agent B, read-only review before the separate local date-fix commit.

**Verdict: PASS for runtime isolation, existing fixture reuse, historical preservation evidence and absence of package/schema changes.** This is not physical-actuator or security-warning remediation approval. NU1902 remains separately assessed and unresolved; `NU1902_ASSESSMENT.md` was not modified by this guard review.

## Actual process guards independently verified

Observed listeners: backend5418/PID17076 and frontend5373/PID22708, both127.0.0.1. Actual process parents24412/4756 match the restarted runtime receipts. I read a strict, case-insensitive environment whitelist using psutil; no JWT/password variables were requested or printed. Receipt: [independent-runtime-guards.json](independent-runtime-guards.json).

- Backend URL `http://127.0.0.1:5418`.
- Actual connection string uses exactly `SmartFarmPhase7BrowserQA_20261211_774eb6cd` on localdb, the same previously approved disposable clone; no new fixture database or live catalog substituted.
- MQTT=false; command dispatch=false; ACK filter empty; command creation=false; manual irrigation=false.
- Automatic evaluation=false; DryRun=true; alert/aggregation/development workers=false.
- Frontend API base `http://127.0.0.1:5373`, E2E=true, CONTROL_DISABLED=true; local proxy targets5418. No control guard was relaxed to test date fields.

## Data reuse and preservation

Read `start-history-runtime.ps1`, manifest, final audit and reuse comparison. Independently parsed previous acceptance final audit and current final audit: their complete `state` objects are exactly equal, including owner claims, disabled/offline fixture device, manually acknowledged alert, two terminal Stopped logs with DeviceReportedCompleted=false, disabled audited rule, deleted/disabled/unlinked camera and retained snapshot count. New owner refresh-token rows from the UI password login are the explicitly allowed authentication side effect; they are outside the domain-state comparison.

[Final audit](fixture-final-audit.json) records PASS:36,506 inherited rows, zero differences, original source commands unchanged, migration history unchanged; zero fixture commands, active sessions and enabled rules. [Reuse comparison](fixture-reuse-comparison.json) agrees and records matching canonical state hashes. I independently verified object equality; I did not rerun the database auditor or query any database. Database-preservation conclusions rely on the recorded coordinator audit plus reviewed auditor implementation.

## Protected Phase7 and date-change scope

Protected original remains HEAD `335b4087f4797d1481f59dc3d0d1ef57761a6a2c`, tracked status clean. Rehashed its five original recorded guard/schema files: zero mismatches.

The integrated checkout had staged date-fix source/tests and QA documentation/evidence when inspected. A `git diff HEAD` path check for csproj/props/targets/package locks/global.json/appsettings/migrations/config returned no paths. Package/project/lock/runtime guard/schema changes are absent; the NU1902 document is assessment only. No dependency upgrade or migration is included. The date working change is distinct from prior browser-fix commit07d7518; staging is not itself proof of a completed local commit.

Reuse coordinator-targeted test and Browser MCP evidence; Agent B ran no tests and performed no UI/DB/service mutation. The earlier same-day defect must only be considered repaired on the basis of the date-specific code/UI regression review, not this isolation-only verdict. This report establishes that those checks used the approved unchanged synthetic fixture scope with command paths locked.

## Limits / handoff

Safe for the coordinator to proceed with the authorized separate local commit after the other code/UI reviewer passes; no push/merge/promotion is implied. Original float FAIL_OPEN_RISK and physical actuator NO-GO remain. Runtime was still running during this independent environment observation; stopping owned runtime belongs to the coordinator. This report and environment receipt were created after the earlier evidence index and should be included if that index is refreshed.
