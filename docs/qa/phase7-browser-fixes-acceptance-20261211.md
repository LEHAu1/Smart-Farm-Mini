# Phase7 browser fixes — local integration acceptance, 2026-12-11

Branch: `codex/phase7-browser-acceptance`, based on preserved Phase7 `335b4087f4797d1481f59dc3d0d1ef57761a6a2c`.

Follow-up: the date-filter defect recorded below was separately authorized and corrected after commit07d7518. See [local-calendar date-filter acceptance](history-date-filter-acceptance-20261211.md) for26targeted cases, Browser MCP evidence and independent PASS. Original failure screenshots remain historical evidence. No Phase7 promotion or dependency upgrade followed; NU1902 and physical NO-GO remain separate.

Only approved patch SHA256 `A7356A5E3B3C29BA8A756FDF676E30F4638497A11465AB0E49856E7784A9CF7F` was applied. Five source/test files,43insertions/5deletions; no broad feature merge, runtime configuration, dependency or migration changes. Original Phase7 branch/worktree remains unchanged. Acceptance evidence/documentation is additional to those five files; evidence-folder attributes preserve raw captured bytes across Git checkouts.

## Results

| Check | Verdict | Evidence |
| --- | --- | --- |
| Integrated backend build | PASS with existing warning | [Build log](evidence/phase7-browser-20261211/integrated-build.log):0errors; preexisting NU1902 moderate advisory for Identity10.0.0, not changed in this patch. |
| Targeted backend regressions | PASS | [41passed](evidence/phase7-browser-20261211/integrated-backend-tests.log), limited to camera provider/private store and irrigation service tests. |
| Frontend build/typecheck and affected tests | PASS | [Build](evidence/phase7-browser-20261211/frontend-build.log), [typecheck](evidence/phase7-browser-20261211/frontend-typecheck.log), [5Phase7 irrigation tests](evidence/phase7-browser-20261211/integrated-irrigation-tests.log). Earlier active-feature10tests are reused historical evidence, not the integrated count. |
| Synthetic camera capture/preview | PASS | Actual Browser MCP Add/Edit/enable unassociated TEST ONLY camera → Capture → gallery668B JPEG → decoded2x2 preview. [Capture](evidence/phase7-browser-20261211/camera-capture-integrated.jpg), [28x28preview/modal screenshot](evidence/phase7-browser-20261211/camera-preview-integrated.jpg). Tiny synthetic image only; no physical or continuous-stream claim. |
| Audited rule deletion | PASS as explicit conflict | UI Delete/confirm →409 with audit-retention/disable reason; rule/history remain. [Screenshot](evidence/phase7-browser-20261211/audited-rule-conflict-integrated.jpg). |
| Unused rule deletion | PASS | UI creates a disabled unused rule then Delete/confirm succeeds; only audited rule remains. [Screenshot](evidence/phase7-browser-20261211/unused-rule-deleted-integrated.jpg). |
| Alert resolution/persistence | PASS | Ordinary owner filters device/Info/unresolved, clicks resolve; unresolved1→0, manual acknowledgement persists after browser reload. [Before](evidence/phase7-browser-20261211/alerts-before-resolve.jpg), [persisted later](evidence/phase7-browser-20261211/alerts-persisted-later.jpg). Immediate post-reload screenshot timed out; post-reload DOM and later screenshot establish persistence. |
| Populated irrigation history/device/mode/reset | PASS, bounded | Two terminal synthetic records displayed; Manual11s and Automatic23s filter separately; device selection, empty date exclusion and reset work. [Populated history](evidence/phase7-browser-20261211/history-populated.jpg). |
| Same-day history date filter | FAIL, preexisting and unchanged | From10Dec/to10Dec returns0rows despite a row at12:00local10Dec. [Failure](evidence/phase7-browser-20261211/history-date-inclusion.jpg). Changing end date to11Dec returns that row. [Comparison](evidence/phase7-browser-20261211/history-date-broadened.jpg). |
| Fixture isolation/historical integrity | PASS | [Final audit](evidence/phase7-browser-20261211/fixture-final-audit.json):36506inheritedclone rows unchanged, source5commandrows and migrationhistory fingerprints unchanged;0fixturecommands/activesessions/enabledrules. |

All business actions used trusted Browser MCP clicks, fills, selects, confirmation dialogs and reload. Domain/EF setup and read-only integrity observations are preparation/QA, not substitutes for UI workflow execution. Tool stale-ref/duplicate-locator/screenshot failures were preserved as limitations and recovered without forcing controls or injecting authentication.

## Exact fixes and safety boundaries

- `SyntheticCameraTestProvider`: replace malformed embedded JPEG with validated2x2 bytes, preserving TEST ONLY label, Testing-only eligibility and physical-offline status. The new regression passes real provider output through production image validation; validation was not weakened.
- `IrrigationRuleRepository`: map only tracked deleted-rule SQL547 with exact `FK_IrrigationEvaluationHistory_IrrigationRules_RuleId` to the existing409 business conflict. Preserve restrictive FK and all audit rows. Exception accepts explicit message while retaining previous default behavior; frontend renders the server reason as text. All affected consumers were rebuilt.

No production dispatcher/firmware/auth/schema logic changed. Exact named-FK handling is deliberate; a renamed constraint is not covered. Existing DELETE Swagger metadata lacks409 annotation. No new automated SQL547/frontend-message test was added; actual integrated browser result covers the observed case.

## Disposable fixtures

New clone: `SmartFarmPhase7BrowserQA_20261211_774eb6cd`, copied with COPY_ONLY/checksum backup+verified restore from explicitly disposable `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38`; no live database or migration involved.

An offline Domain/EF tool created one new ordinary User owner, one disabled/offline TEST ONLY device, one unresolved Info alert and two terminal Stopped logs before its single SaveChanges. Manual starts2026-12-09T05:00Z/11seconds; Automatic starts2026-12-10T05:00Z/23seconds. Both have TEST ONLY notes, null measurements and DeviceReportedCompleted=false. One additional disabled rule+Blocked dry-run evaluation is necessary for the approved audited-deletion retest; no evaluator was activated. Unused rule and synthetic camera were created through UI.

Final state: alert manually resolved; device offline/disabled; both logs remain terminal; audited rule/history retained disabled; unused rule removed; synthetic camera soft-deleted/disabled with one snapshot retained. No new command or active irrigation session was created. Credentials, database files/backups and row-level private fingerprints remain ignored local artifacts and are not committed.

Runtime used frontend5373/API5418 on127.0.0.1 only, clone-specific private storage, MQTT/dispatch/ACK intake/command creation/manual/evaluator/alert/aggregation writers disabled, dryRun=true and VITE_CONTROL_DISABLED=true. Existing telemetry demo was not replaced. Protected launchers have identical Git/source content; checkout CRLF/LF may differ between worktrees without a logical guard change.

## Initial promotion decision (commit07d7518)

The two approved fixes are verified for a local scoped commit. Overall business acceptance/promotion is held by the preexisting history date-filter defect: `frontend/smartfarm-web/src/pages/History/index.tsx:57–58` converts both date-only bounds to UTC midnight; repository applies an inclusive upper timestamp, excluding later times on the selected end date. A separate authorized change should define local-calendar-day semantics and test boundaries; it is outside this exact patch scope and was not fixed here.

Independent [integration QA](AGENT_A_INTEGRATED_FIX_QA.md) and [fixture/isolation QA](AGENT_B_INTEGRATED_ISOLATION_QA.md) both approve the scoped local commit. Actual process environment guards were verified independently, and27static local evidence hashes matched. The portable sanitized evidence subset has its own [SHA256 index](evidence/phase7-browser-20261211/SHA256.json); private runtime/credentials/backups/database files are excluded.

Temporary integration listeners5373/5418 were closed after exact PID/start-UTC/command-line verification; original services were untouched and the disposable clone was retained. No promotion, push or merge is authorized by the local commit. Physical actuator remains **NO-GO** because earlier float FAIL_OPEN_RISK and electrical/default-OFF/cutoff acceptance remain unresolved. No firmware or hardware operation occurred.
