# Phase7 browser-fix integration checkpoint — 2026-12-11

- Branch `codex/phase7-browser-acceptance`, exact base `335b4087f4797d1481f59dc3d0d1ef57761a6a2c`; original Phase7 worktree/ref preserved.
- Applied only reviewed compatible patch SHA256 `A7356A5E3B3C29BA8A756FDF676E30F4638497A11465AB0E49856E7784A9CF7F`, five source/test files. No raw feature merge or schema/config/dependency change.
- Integrated build/typecheck PASS; targeted backend41/frontend5tests PASS. Existing NU1902 moderate Identity warning recorded; no unrelated suites repeated.
- Approved Domain/EF fixtures provisioned in new disposable clone `SmartFarmPhase7BrowserQA_20261211_774eb6cd`; normal owner, disabled device, Info alert, two terminal synthetic logs, disabled audited rule/dry-run evaluation. No commands, active sessions, enabled rules or migrations.
- Actual Browser MCP PASS: normal password login; alert resolve and reload persistence; populated/device/mode history; synthetic capture/preview; audited-rule409 and unused-rule delete.
- Historical audit PASS:36506inheritedrows unchanged, originalsource5commandrows and migration fingerprints unchanged. Camera soft-deleted/disabled, snapshot retained; fixture history retained.
- Initial FAIL: same-day history end-date filter excluded a noon row. It was outside the first patch and was subsequently authorized/fixed separately below; original evidence retained. Physical actuator NO-GO remains.
- Initial Agent A integration QA and Agent B isolation/history QA PASS for the first scoped local commit; its date-filter HOLD was subsequently resolved by the separate follow-up below. Original Phase7 tracked source/ref remains unchanged.
- Temporary runtime5373/5418 closed after exact process identity checks; disposable clone/evidence retained. No original service stopped or replaced. This checkpoint accompanies the authorized local commit; obtain its final HEAD from Git.
- See `docs/qa/phase7-browser-fixes-acceptance-20261211.md`. Only sanitized static acceptance evidence is included. Private credentials/backups/DB files/full inherited hashes/fixture tooling remain outside this checkout and must not be committed. No push/merge or physical activation.

## Separate History date fix — complete local acceptance

- Previous approved five-file patch already committed as07d7518; no duplicate commit. This follow-up uses browser-local calendar dates converted to UTC `[from,next-day-start)`, with additive `toExclusiveUtc` and preserved valid legacy inclusive `toUtc` behavior.
- Explicit invalid/reversed-range error prevents history requests; pending requests cannot restore stale results. Calendar increment plus next-midnight normalization handles NY23/25hour days and São Paulo skipped-midnight DST. No timezone/dependency/schema/guard change to the host/application configuration.
- Final targeted evidence:13calendar helper+3History component+10backend boundary/compatibility cases PASS, final build/typecheck PASS, actual Browser MCP same/multi/previous-day/invalid/reset PASS. Unrelated suites and completed hardware/camera/alert flows reused.
- Reused same disposable clone774eb6cd; complete domain fixture state hash unchanged;36506inheritedrows/source5commands/migrations unchanged;0fixturecommands/active logs/enabled rules. No reprovisioning; ordinary QA-owner login tokens permitted.
- Independent source/UI QA and actual runtime/data-guard QA PASS before separate local commit. Temporary5373/5418 closed with exact identity guards; original Phase7HEAD335b4087/oldservices unchanged. No remote operations/promotion/hardware actions.
- Date blocker closed for this tested software scope; see `docs/qa/history-date-filter-acceptance-20261211.md`. NU1902 separately assessed in `docs/qa/NU1902_ASSESSMENT_20261211.md`; no upgrades/suppression, security remediation requires its own approval. Physical NO-GO remains. This checkpoint accompanies the separate date-fix commit; final HEAD is available from Git.

## Identity/.NET security maintenance — 2026-12-11

- Verified security worktree `codex/identity-security-1016`, baseline HEAD `c31489bab2fee8c0088d88f594693fd81eaba31a`; release ancestry `integration/deadline-delivery` retained.
- Approved package pins applied: Identity.EntityFrameworkCore, EF Core SQL Server and Design `10.0.16`; ASP.NET Core runtime pinned `10.0.16`; SDK pinned to `10.0.405` with latestPatch roll-forward.
- Official SDK installed user-locally. Restore/build and vulnerable-package audit pass; targeted auth/token regressions 21/21 pass; EF model has no pending changes.
- Testing Backend loaded CoreCLR, Identity EF/Core and EF SQL Server `10.0.16`, returned Ready for the exact disposable fixture with MQTT, command creation/dispatch, ACK and workers disabled. Fixture counts and constraints unchanged; no migration/write/live DB action.
- See `.ai/IDENTITY_SECURITY_PATCH_REPORT.md`. Local commit will be created only after the final staged review; no remote operation is authorized or performed.
