# History local-calendar date filter — 2026-12-11

Separate follow-up on `codex/phase7-browser-acceptance`, based on `07d7518fdfabf8923c3f985e6b3f8a051676b328`. The independently approved five-file camera/rule patch was already committed there and was not committed twice. Original Phase7 remains `335b4087f4797d1481f59dc3d0d1ef57761a6a2c`.

## Behavior and API compatibility

History now interprets From/To as calendar dates in the browser/device's local timezone, matching the local row timestamps. It parses numeric calendar components, takes local midnight for From and advances To by one calendar day, then converts both to UTC. It does not parse date-only ISO as UTC or add a fixed24hours; DST days may have23/25hours. Same-day selection is valid. Impossible, reversed or unsupported UTC-conversion bounds show a visible error and clear results without a history request. Previous requests are aborted/ignored so stale results cannot replace invalid-range feedback.

| Query bound | Meaning |
| --- | --- |
| `fromUtc` | Inclusive lower bound: `StartedAtUtc >= fromUtc`. |
| `toExclusiveUtc` (new, optional) | Exclusive upper bound: `StartedAtUtc < toExclusiveUtc`; UI sends UTC for the next local-calendar-day start. |
| `toUtc` (legacy, optional) | Existing inclusive upper bound remains `StartedAtUtc <= toUtc` for valid old queries. |

The API rejects simultaneous upper-bound kinds, reversed legacy ranges and reversed/empty exclusive ranges with400 before querying history. A legacy inclusive point range remains valid. Owner/device/mode predicates, pagination and auth checks are unchanged. Changed interfaces/consumers were rebuilt together; this is additive HTTP-query compatibility, not a claim that old compiled.NET consumers can use a changed method signature without rebuilding.

Example in UTC+7:10Dec→10Dec sends `fromUtc=2026-12-09T17:00:00Z` and `toExclusiveUtc=2026-12-10T17:00:00Z`. The noon10Dec record is included; next local midnight is excluded.

## Targeted verification

| Check | Result / evidence |
| --- | --- |
| Calendar-boundary helper |13PASS: same/multi-day, year boundary, exact midnight exclusion, UTC+7/UTC, New York DST23/25hours, São Paulo skipped-midnight DST, invalid/reversed/year limits/leap day/open bounds. [Final calendar tests](evidence/history-date-20261211/frontend-calendar-boundary-tests.log). |
| History component workflow |3PASS: sends exclusive UTC bounds, rejects reversed range without request and recovers after reset, ignores late stale response. [Retest](evidence/history-date-20261211/frontend-workflow-retest.log). Initial combined run had one test text-matcher error because footer text spans elements; test corrected, not product behavior. Later helper correction reran its13affected cases; unchanged component/backend evidence was reused. |
| Backend boundaries/compatibility |10PASS,0skipped:5validation/forwarding unit cases,4read-only existing-clone SQL cases and1existing paged-history test. Covers same/multi-day, exact lower inclusion/upper exclusion and legacy inclusive point/end compatibility. [Log](evidence/history-date-20261211/backend-boundary-tests.log). No database provisioning/write/migration in these tests. |
| Build/typecheck |PASS: [Final frontend build including typecheck](evidence/history-date-20261211/frontend-build-final.log). Backend/WebAPI/affected consumers rebuilt by targeted test build. Preexisting NU1902/chunk warnings remain disclosed. |
| Browser MCP |PASS: normal password login,10→10 noon23s row,9→10 both rows,9→9 only11s row, reversed11→10 explicit error/no history GET, reset both rows. Actual clicks/fills/reset only; network listing observes resulting UI requests and is not an API substitute. [DOM/request evidence](evidence/history-date-20261211/browser-history-results.json), [post-correction UI recheck](evidence/history-date-20261211/browser-history-final-recheck.json), [final same-day screenshot](evidence/history-date-20261211/same-day-final.jpg), [invalid-range screenshot](evidence/history-date-20261211/invalid-range.jpg). Earlier screenshot timeouts recovered; no force/eval/auth injection. |
| Data integrity |PASS: reused exact clone `SmartFarmPhase7BrowserQA_20261211_774eb6cd`, no domain-fixture reprovisioning. [Final audit](evidence/history-date-20261211/fixture-final-audit.json):36506inherited rows unchanged, source5commands and migrations unchanged,0fixturecommands/active logs/enabled rules. Existing QA alert/log/rule/camera state retained; ordinary QA login may add that owner's refresh-token rows. |

Independent review identified a skipped-midnight edge before commit: advancing a date normalized to01:00 could keep01:00 on the following day. The added São Paulo regression first failed, then passed after normalizing the next-day boundary back to midnight. All13calendar cases passed after that correction. These timezone/DST changes were confined to test-process environments; no host timezone or physical device configuration was changed.

Only date-related tests ran:26distinct targeted cases in the final evidence set. Prior camera/alert/firmware/native/full regression evidence was reused. [Canonical domain-state comparison](evidence/history-date-20261211/fixture-reuse-comparison.json) is identical to the preceding acceptance state; no domain fixtures were reprovisioned. Live databases and original Phase7 data were not modified.

## Independent QA, security and promotion

Independent [source/UI QA](HISTORY_DATE_INDEPENDENT_QA_20261211.md) and [runtime/data QA](HISTORY_GUARD_DATA_QA_20261211.md) both PASS. Actual process guards were verified against the reused clone, original Phase7 remains clean at335b4087, and the earlier date-filter HOLD is closed within this tested software scope. The separate local commit is ready; broader promotion is a separate decision and has not been performed.

Temporary history QA listeners5373/5418 were closed using exact process PID/start-UTC/command-line checks; original services and fixtures were retained. No Phase7 promotion, push/merge, migration, firmware or hardware operation is authorized. Actuator remains **NO-GO**.

NU1902 was assessed independently in [its separate report](NU1902_ASSESSMENT_20261211.md). Affected Identity packages/runtime are confirmed; an exposed passkey exploit route was not demonstrated in this custom password/Google/JWT application. Security maintenance requires separate approval for patched Identity/EF10.0.16+ and ASP.NET Core10.0.16+ delivery and affected auth regression checks. No package/project/lockfile upgrade, installation, audit suppression or unrelated dependency change was made. The date fix does not close that warning.
