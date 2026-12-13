# Phase 8 database rehearsal

- Local acceptance DB: `SmartFarmMini_Phase8_LocalDemo_20261212_A5EB08FF`; the guarded launcher verified the exact database and 13 expected migrations, with MQTT/commands/ACK disabled. It does not run migrations at startup.
- Existing disposable migration/quota test previously passed migration → rollback → reapply and tested ownership/quota boundaries; it did not access `SmartFarmMiniDb`.
- New logout-all SQL integration test created and retained `SmartFarmMini_SessionRevoke_1124e21f953c41348821170e6e8b0e3e`, migrated the current model chain, and verified account scoping, expiry handling and idempotence. **2/2 targeted tests passed** including controller coverage.
- After Browser MCP logout-all, exact-DB guarded `SELECT` showed 0 active refresh sessions and 4 revoked sessions for the tested account.

No live database, live migration, firmware, MQTT broker or physical actuator was used. The acceptance DB contains test users/snapshots and is **not** a sanitized public-demo database.
