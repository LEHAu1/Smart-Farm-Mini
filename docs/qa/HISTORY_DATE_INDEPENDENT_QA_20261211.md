# Independent history-date code/UI QA — 2026-12-11

**Verdict: PASS for the separate scoped local date-fix commit, after the skipped-midnight correction. No remaining blocking source issue found.** The earlier same-day history-filter failure is repaired in this acceptance scope. No automatic Phase7 promotion, push, merge, dependency remediation or physical-actuator approval follows.

I read the actual staged production/helper/test diff and final helper correction, supporting logs, actual Browser MCP records and screenshots. I ran no tests, database queries, UI actions, services or Git mutations; only this report was written outside the integration checkout.

## Correctness and compatibility

- `frontend/smartfarm-web/src/utils/history-date-range.ts:5` parses four-digit calendar components and validates actual local date; `setFullYear` avoids the1900remapping for years0–99. Invalid/out-of-supported UTC bounds and reversed ranges return explicit errors.
- Helper23–33returns `[local start, next local day start)` as UTC strings. Calendar increment avoids fixed24hour assumptions. The new `setHours(0,0,0,0)` after `setDate(+1)` at30corrects DST-at-midnight normalization: São Paulo2018-11-04starts01:00local/03:00Z, while next midnight is02:00Z, not03:00Z. Both numeric/UTC-year validation and DST behavior are covered by meaningful helper cases.
- `pages/History/index.tsx:50` rejects invalid ranges before history GET, clears obsolete rows and renders an accessible explicit error. Valid requests send additive `toExclusiveUtc`, not legacy `toUtc`. Abort cleanup and `signal.aborted` checks at71–81prevent old requests from restoring rows/loading state after a changed or invalid filter. Date labels now identify browser/device local time.
- Backend `IrrigationController.cs:244`→`IrrigationService.cs:254`→repository48propagates the optional bound without dropping owner/device/mode filters. Service257rejects both upper-bound forms, reversed legacy range and empty/reversed exclusive range before querying. Existing valid inclusive point/range semantics remain `StartedAtUtc<=toUtc`; new repository82uses `<toExclusiveUtc`. HTTP query compatibility is additive; .NET interface signatures changed and affected consumers were rebuilt, rather than claiming binary compatibility with unrecompiled callers.
- No schema, migration, package/lockfile, authentication, firmware, telemetry or actuator guard change appears in this scoped production diff. The original camera/rule fixes remain in previous commit07d7518and are not reimplemented by this patch.

## Final targeted evidence reviewed

| Evidence | Verdict and limits |
| --- | --- |
| `frontend-calendar-boundary-tests.log` |13helper cases PASS after final correction: same/multi-day, year rollover, exact midnight, UTC/UTC+7, New York23/25hDST, São Paulo midnight gap, invalid/reversed/open/leap/year limits. `midnight-dst-before-fix.log` independently records new regression1FAIL/12PASS before correction. |
| `frontend-workflow-retest.log` |3component cases PASS: correct UTC bounds, reversed/no-query/reset, late stale response ignored. Earlier matcher-only test failure is not hidden; it was a test assertion issue. Unchanged workflow cases were not redundantly rerun after the two-line helper correction. |
| `backend-boundary-tests.log` |10PASS/0skip:5service validation/forwarding cases,4read-only existing-clone repository cases and1existing paged-history case. SQL cases use explicit localdb+QA-clone-name guard, perform no seed/SaveChanges/migration, and prove lower-bound inclusion, upper exclusion and retained legacy inclusive point/end behavior. |
| `frontend-build-final.log` |Final frontend build/typecheck PASS after skipped-midnight correction. Backend/affected consumers were rebuilt by targeted backend tests. Existing NU1902/chunk warnings are retained, not remediated here. |
| `browser-history-results.json` |Actual normal-user Browser MCP fills/selects/reset prove10Dec→10Decincludes23snoon row;9→10includes both rows;9→9only11s; reversed11→10shows error/0rows with no history GET in observed requests; reset restores rows. Observed request uses UTC+7bounds09Dec17:00Z→10Dec17:00Zexclusive. Network records observe UI execution, not substitute API business tests. |
| `browser-history-final-recheck.json`, `same-day-final.jpg` |After final helper correction/HMR, actual fills again produce10Dec→10Decone23srow. I visually inspected final same-day screenshot and invalid-range screenshot; both agree with the recorded DOM. |

Final evidence represents26distinct targeted cases:13helper+3workflow+10backend. Old firmware/native/camera/alert/full regression evidence was reused; this review did not rerun anything.

## Preservation and approval boundary

Reviewed final audit/reuse comparison and Agent B's independent `HISTORY_GUARD_DATA_QA.md`:36,506inherited rows/0differences, original five source commands and migrations unchanged, domain fixture state identical, zero fixturecommands/active logs/enabledrules. Ordinary QA authentication may create its permitted refresh tokens. No new domain fixtures are required or claimed; no physical pump activity is represented by the two terminal synthetic logs.

Agent B independently verified actual process guard whitelist: same disposable clone, loopback runtime, MQTT/dispatch/ACK/creation/manual/evaluation/alert/aggregation off, dryRun/controlDisabled true. Original protected Phase7 source/ref and guard hashes remain unchanged. These conclusions reuse the coordinator audit and independent guard review, not new database operations by this reviewer.

Ready for the user-authorized **separate local commit** containing only date-related source/tests and accurate sanitized acceptance/QA/NU1902-assessment documentation. Update the pending QA closeout line and public integrity manifest to reflect final13helper cases and final evidence before commit. Do not include runtime scripts, fixture tools, credentials, database/backups or full-row fingerprints.

The previous date-filter promotion blocker is closed for the tested bounded software behavior. Overall release/promotion still requires its own decision; NU1902 remains separately assessed/unresolved and physical float/electrical acceptance remains **NO-GO**. No package upgrade, warning suppression or physical action is authorized by this PASS.
