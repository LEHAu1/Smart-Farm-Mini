# Phase 4 — Database activation readiness (source-only)

**Ngày:** 07/12/2026 (Asia/Saigon)
**Worktree:** `integration/deadline-delivery`
**HEAD:** `adc0c985b3b67e4b3e9f088cc32a974b56b1496d`

## Kết quả trong phạm vi hiện tại

Đã đối chiếu source migrations và SQL script được tạo trước đó bằng thao tác chỉ đọc trên file. **Không kết nối SQL Server/LocalDB, không truy cập `SmartFarmMiniDb`, không kiểm tra live schema, không backup/restore, và không thực thi SQL hay migration.** Việc kiểm tra database live được giữ lại cho tới khi có phê duyệt riêng như Phase 4 yêu cầu.

Source có 11 migration theo thứ tự:

1. `20261105051702_InitialCreate_v2`
2. `20261113150000_SensorReadingCompatibilityFix`
3. `20261122120000_AddGoogleAuthColumns`
4. `20261124120256_CanonicalSchemaAlignment`
5. `20261124120435_IdentityKeyAndSoftDeleteIndex`
6. `20261124121439_RefreshTokenExpiryInvariant`
7. `20261125012849_AddDeviceCommandDispatchLeases`
8. `20261204120000_AddTelemetryAlertResolutionAndActiveIndex`
9. `20261205100738_AddCameraMonitoring`
10. `20261207120000_AddManualIrrigationSafety`
11. `20261207142449_AddAutomaticIrrigationEvaluationHistory`

Đã đọc `Up`/`Down` của migrations #8–#11. Chúng thêm alert resolution/index; camera và snapshot với owner-scoped FK; idempotency/irrigation-log liên kết và filtered uniqueness indexes; cuối cùng là `IrrigationEvaluationHistory` với check constraint bắt buộc `IsDryRun = 1` và `CommandCreated = 0`. Đây là mô tả source, không xác nhận live database có hoặc thiếu các cấu trúc này.

## Hashes

Migration source files và script được hash SHA-256 từ worktree hiện tại:

| Migration source | SHA-256 |
|---|---|
| `20261105051702_InitialCreate_v2.cs` | `7C015F4548AFAD0A580F16163E8005C7A16B79E838F5F42B57F9910D3C2C2021` |
| `20261113150000_SensorReadingCompatibilityFix.cs` | `36CE503B7362C83E96D0E2A3F2B394A8FF7680DF81EC4ECB7E86F3A4E0F3B1DE` |
| `20261122120000_AddGoogleAuthColumns.cs` | `F5765D4FAC53FCC8BAA7AFB13E60E83F986CC2E97A6A9D4807A4642F02D94D46` |
| `20261124120256_CanonicalSchemaAlignment.cs` | `43B4C0ABF36487AFCC26FCA1EBCD6B0FA34DFA7F8C17757B8E39B6EFB864F893` |
| `20261124120435_IdentityKeyAndSoftDeleteIndex.cs` | `EF17B716159932B13699C22C60166FFDDD0203CD838330EBD903309422917291` |
| `20261124121439_RefreshTokenExpiryInvariant.cs` | `872A008345B36A9B4F07900C2B2C953D9CED91A6F538756BB55D70399CA9E05D` |
| `20261125012849_AddDeviceCommandDispatchLeases.cs` | `132507A502E0F6305DF2EE8CA9858D85A1E0EE33F89F1BAA7D56BB45CA825105` |
| `20261204120000_AddTelemetryAlertResolutionAndActiveIndex.cs` | `C9CC0A8EFB64E014EC7E062D3DC8F1C0570EF84A8848F616E506C838F4B7FB3E` |
| `20261205100738_AddCameraMonitoring.cs` | `90602E345EE36E48FFE5A6CD6CE8F9D5644B905804729AD8E92528D948FA3E67` |
| `20261207120000_AddManualIrrigationSafety.cs` | `187C75574B4245D1A5A57E13B93632493009E0729DFADFADBB7AF86E77EABAC5` |
| `20261207142449_AddAutomaticIrrigationEvaluationHistory.cs` | `B768BC94A742705AA0CF71B922F0766771102885BA438A8B5FCF94E5985A3CE9` |

Generated SQL file: `.ai/phase3-runtime-temp/phase3-migrations-8-to-11.sql`
SHA-256: `2B0C95C46BA4E2731430C920CCE3C0E5EDEF1329E2658855B829DE87912480BB`
Scope: SQL for migrations #9–#11, generated from the repository migration chain after #8. The file has **not** been applied to a live database. Recompute and compare the hash before any rehearsal or deployment; a changed hash requires review.

## Status and limits

- Migration source/hash verification: **PASS** (local files only).
- Existing Phase 3 upgrade rehearsal: **PASS** on a disposable fixture, source revision and test evidence documented in `.ai/SMARTFARM_DEADLINE_DELIVERY_PHASE3_REPORT.md`.
- Current live database identity/history/schema/data: **NOT VERIFIED** in Phase 4; do not infer it is at migration #8.
- Live activation readiness: **BLOCKED pending read-only preflight and separately approved backup/clone rehearsal**.
- No live migration is authorized by this source-only check.

## Operator approval requested before database work

Please explicitly authorize this bounded next phase against the named local Development database only:

1. **Read-only preflight**: verify SQL Server instance, `DB_NAME()`, database state and file paths; inspect migration history/schema, data integrity/count snapshots, pending commands/leases, active writers and free space. Stop on identity mismatch or any unsafe/inconsistent state. No application changes or writes during preflight.
2. **Backup**: after preflight passes, create one fresh `COPY_ONLY`/`CHECKSUM` backup to a new collision-checked path, then run `RESTORE VERIFYONLY` and inspect backup file metadata. This writes a backup file but does not alter database contents.
3. **Clone rehearsal**: restore that backup as a uniquely named disposable clone using new MDF/LDF paths, never `WITH REPLACE`; apply only the reviewed pending migrations to that clone; compare schema and verify business data preservation, command/lease state, and rollback readiness. Do not delete the clone or backup afterward without separate authorization.

This requested approval does **not** include applying migrations to the live database. Live deployment requires a separate approval after the clone rehearsal passes. No live credentials, SQL output, or business data are included in this report.
