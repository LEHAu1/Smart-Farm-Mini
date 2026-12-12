# Phase 4 — Live DB Preflight và Clone Migration Rehearsal

**Final verdict:** `CLONE_REHEARSAL_PASS / LIVE_DB_UNCHANGED`

**Ngày:** 08/12/2026 (Asia/Ho_Chi_Minh)

**Worktree:** `C:\Users\Lenovo\AppData\Local\Temp\SmartFarmDeadlineIntegration_20261207`, branch `integration/deadline-delivery`
**Live migration:** Không thực hiện.

## Kết quả cuối cùng

`SmartFarmMiniDb` chưa bị thay đổi: vẫn có tám migration history records, 3 Users, 3 Devices, 25,531 SensorReadings và 5 DeviceCommands; năm command vẫn là `START_PUMP`, Status=`1` (Pending). Không có object của migrations #9–#11 trong live database.

Bản backup mới được tạo với `COPY_ONLY, CHECKSUM`, xác minh được bằng `RESTORE VERIFYONLY`, và được phục hồi vào database disposable riêng. Clone được nâng cấp qua migrations #9–#11; có đủ 11 history records. Schema checks, EF model-drift check, integrity checks và đối chiếu các dòng dữ liệu nghiệp vụ đều đạt. Backup và clone được giữ nguyên.

## Live database — preflight và hậu kiểm chỉ đọc

- SQL Server instance: `LAPTOP-UKV16E8V\LOCALDB#C2E3266A`.
- Database: `SmartFarmMiniDb`, ONLINE.
- MDF/LDF: `C:\Users\Lenovo\SmartFarmMiniDb.mdf` (72 MiB allocated), `C:\Users\Lenovo\SmartFarmMiniDb_log.ldf` (8 MiB allocated).
- Preflight: không có listener Backend trên 5205, tiến trình `dotnet`, transaction mở hoặc writer session được quan sát; DBCC CHECKDB/CHECKCONSTRAINTS không báo lỗi.
- Hậu kiểm lần cuối: history có đúng 8 records, mới nhất `20261204120000_AddTelemetryAlertResolutionAndActiveIndex` (ProductVersion `10.0.13`); Users 3, Devices 3, SensorReadings 25,531, DeviceCommands 5; `Cameras`, `CameraSnapshots`, `IrrigationEvaluationHistory` không tồn tại.
- Không chạy migration/adoption hay DDL trên `SmartFarmMiniDb`.

## Backup và clone

- Backup: `C:\Users\Lenovo\SmartFarmMiniDb_Phase4_20261208_a5c59b2c12a84d08a76d070b9cdcd57c.bak`.
- Kích thước: 14,995,456 bytes. SHA-256: `F68BF7D92FDF682104CE7E29C7AF3ABD2594F2448CED0037700691A9393C93B1`.
- `BACKUP ... WITH COPY_ONLY, CHECKSUM` thành công; `RESTORE VERIFYONLY ... WITH CHECKSUM` xác nhận backup set hợp lệ. FILELISTONLY/HEADERONLY xác nhận database nguồn, logical files và cờ checksum/COPY_ONLY.
- Clone: `SmartFarmMiniDb_Phase4Clone_20261208_a5c59b2c12a84d08a76d070b9cdcd57c`, ONLINE; MDF/LDF riêng, không ghi đè database nào và không dùng `WITH REPLACE`.
- Backup và clone được giữ nguyên, không xóa.

## Lịch sử sự cố và các checkpoint trung gian

Phần này ghi lại diễn biến; trạng thái tại checkpoint cũ không phải verdict cuối.

1. **Clone được restore:** ban đầu có đúng tám history records như backup nguồn.
2. **Migration #9 xuất hiện bất ngờ:** một guard sau đó báo history không còn đúng tám records. Read-only inspection phát hiện migration #9 `20261205100738_AddCameraMonitoring` đã có trên clone. LocalDB default trace ghi DDL của `SQLCMD` (login `LAPTOP-UKV16E8V\Lenovo`, SPID 82) lúc `2026-12-08 13:39:16.967–13:39:16.977`: tạo `AK_Devices_Id_OwnerId`, `Cameras`, `CameraSnapshots`, primary keys và indexes. Trace không giữ batch text, nên không xác định được chính xác lệnh gọi/nguồn khởi chạy. Không có bằng chứng EF/.NET process cho các DDL events này.
3. **SQLCMD script #9→#11 không áp dụng được:** script EF-generated được guard vào đúng clone ở trạng thái #9; SQL Server trả `Invalid column name 'IdempotencyKey'` và `IrrigationLogId` tại CREATE INDEX. ALTER ADD và CREATE INDEX nằm cùng batch. Transaction migration #10 rollback khi SQLCMD connection đóng. Read-only hậu kiểm xác nhận không có history/schema thay đổi một phần. Script này không được retry.
4. **EF Core update tiếp theo thành công:** sau khi xác nhận transaction rollback và recheck guard, EF Core database update được gọi với connection override rõ ràng trỏ duy nhất tới clone. Chỉ migrations #10–#11 được áp dụng. Kết quả cuối cùng được ghi bên dưới.

Một collision-check PowerShell trước restore phát sinh null-string non-terminating error khi chuẩn hóa kết quả rỗng. SQL Server sau đó xác nhận restore thành công với database name và file paths riêng, đúng backup và không có `WITH REPLACE`; lỗi check không ngăn restore. Một truy vấn ban đầu dùng chuỗi `Pending` cho cột tinyint nên lỗi; truy vấn sau dùng giá trị enum `1`. Các truy vấn lỗi không ghi dữ liệu.

## Migrations #9–#11 đã rehearsal trên clone

Source hash #10 và #11 khớp readiness manifest:

- #10 `20261207120000_AddManualIrrigationSafety.cs`: `187C75574B4245D1A5A57E13B93632493009E0729DFADFADBB7AF86E77EABAC5`.
- #11 `20261207142449_AddAutomaticIrrigationEvaluationHistory.cs`: `B768BC94A742705AA0CF71B922F0766771102885BA438A8B5FCF94E5985A3CE9`.
- Generated SQL #9→#11 dùng để review (không dùng cho lần áp do batch issue) có SHA-256 `ADB80B002BB0CACC9BC8A4ABD67A0D0629695CA5B58A7758F2899BB5EF73B898`.

Lệnh EF chạy từ root của worktree nêu trên. Connection override dùng Integrated Security và tên clone duy nhất; không dựa vào appsettings hoặc User Secrets:

```powershell
dotnet ef database update 20261207142449_AddAutomaticIrrigationEvaluationHistory `
  --project backend/SmartFarm.Infrastructure/SmartFarm.Infrastructure.csproj `
  --startup-project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj `
  --context SmartFarmDbContext `
  --connection "Server=(localdb)\MSSQLLocalDB;Database=SmartFarmMiniDb_Phase4Clone_20261208_a5c59b2c12a84d08a76d070b9cdcd57c;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
```

Ngay trước update, SQL guard xác nhận đúng instance/database, đúng 9 records đến #9, không có artifact #10/#11, index tiền nhiệm tồn tại, và không có duplicate làm vi phạm unique indexes. EF update build và hoàn tất; có hai non-blocking sentinel warnings cho `Camera.ConnectionStatus` và `DeviceCommand.Status`.

## Hậu kiểm schema, history và model

- `__EFMigrationsHistory`: đúng 11 records, từ `20261105051702_InitialCreate_v2` đến `20261207142449_AddAutomaticIrrigationEvaluationHistory`, ProductVersion `10.0.13`.
- EF `migrations list` đọc đủ 11 migrations trên clone. `migrations has-pending-model-changes` trả: `No changes have been made to the model since the last migration.`
- **#9 Camera monitoring:** `Cameras`, `CameraSnapshots`, unique `AK_Devices_Id_OwnerId`, owner/device-scoped FK và các indexes của camera/snapshot hiện diện.
- **#10 Manual irrigation safety:** `DeviceCommands.IdempotencyKey nvarchar(64) NULL`; `IrrigationLogId uniqueidentifier NULL`; `IrrigationLogs.DeviceReportedCompleted bit NOT NULL DEFAULT 0`; filtered unique indexes cho idempotency, irrigation log/action và một active session/device. `IrrigationRules.IsEnabled` default là 0; filtered unique index predicate `[IsEnabled]=1` hiện diện.
- **#11 Evaluation history:** bảng `IrrigationEvaluationHistory`, CHECK `IsDryRun=1 AND CommandCreated=0`, hai FK với delete action `NO_ACTION`, index Device/EvaluatedAt và unique index Rule/Bucket hiện diện.
- **Lease/expiry từ #7:** `DispatchAttemptCount int NOT NULL DEFAULT 0`, `DispatchLeaseOwnerId uniqueidentifier NULL`, `DispatchLeaseUntilUtc datetimeoffset NULL`, `ExpiresAtUtc datetimeoffset NOT NULL`, `IX_DevCmds_DispatchLease` còn đầy đủ.
- DBCC CHECKDB/CHECKCONSTRAINTS hoàn tất không báo lỗi; clone ONLINE, không còn migration lock/session.

## Bảo toàn dữ liệu và commands

Clone sau migration có Users 3, Devices 3, SensorReadings 25,531, DeviceCommands 5, RefreshTokens 50, IrrigationLogs 0 và IrrigationEvaluationHistory 0. Các cột mới của DeviceCommands còn NULL; không command nào có lease state. Năm commands vẫn là `START_PUMP` Pending.

Đối chiếu dữ liệu chung giữa live và clone bằng `EXCEPT` hai chiều cho `AspNetUsers`, `Devices`, `SensorReadings`, `DeviceCommands`, `RefreshTokens`, `IrrigationRules` và `IrrigationLogs`: mỗi bảng **0 dòng khác biệt ở cả hai hướng**. Do đó payload/status/expiry và các field cũ của commands được bảo toàn; không có command được publish hoặc dispatch.

## Verdict

| Hạng mục | Kết quả |
|---|---|
| Live DB read-only preflight/post-check | PASS |
| COPY_ONLY/CHECKSUM backup và RESTORE VERIFYONLY | PASS |
| Restore vào clone riêng | PASS |
| Migrations #9–#11 trên clone | PASS — áp dụng qua EF Core |
| 11 history records, schema và model drift | PASS |
| Bảo toàn dữ liệu và DeviceCommands | PASS |
| `SmartFarmMiniDb` không bị ghi | PASS — vẫn ở migration #8 |
| Live database migration | NOT EXECUTED; cần phạm vi/phê duyệt triển khai riêng |
| Independent QA do agent khác chạy lại | Chưa được xác nhận trong báo cáo này |

**Kết luận:** `CLONE_REHEARSAL_PASS / LIVE_DB_UNCHANGED`. Backup và clone phải tiếp tục được giữ nguyên. Báo cáo này không xác nhận hoặc cấp phép migration trên `SmartFarmMiniDb`.

# Phase 5 — fresh clone rehearsal from verified backup

**Phase 5 verdict:** `FRESH_CLONE_REHEARSAL_PASS / LIVE_DB_UNCHANGED`
**Exact source revision:** `1b02a5bc51457c8402d99513e32e46f6ecf044a6` on `integration/deadline-delivery`.
**Scope:** Restore the previously verified backup to one new clone, apply EF migrations #9–#11 to that clone only, then verify. No source/live DB write.

## Current LocalDB and backup revalidation

The approved named instance remains `(localdb)\MSSQLLocalDB` (LocalDB 17.0.4025.3). Current runtime server identity is `LAPTOP-UKV16E8V\LOCALDB#A799EB4B`; the earlier report recorded another `LOCALDB#...` suffix after a previous instance restart. This is a LocalDB runtime identity change, not a named-instance/database/path mismatch. Exact live source checks passed: `SmartFarmMiniDb` ONLINE, MDF/LDF paths unchanged, 8 history rows through #8, 3 users, 3 devices, 25,531 readings, 5 commands, no open transactions or active source requests.

Existing backup rechecked without creating a new one:

- Path: `C:\Users\Lenovo\SmartFarmMiniDb_Phase4_20261208_a5c59b2c12a84d08a76d070b9cdcd57c.bak`.
- SHA-256 remains `F68BF7D92FDF682104CE7E29C7AF3ABD2594F2448CED0037700691A9393C93B1`.
- `RESTORE VERIFYONLY ... WITH CHECKSUM` returned `The backup set on file 1 is valid.` `FILELISTONLY` showed the expected logical names `SmartFarmMiniDb` and `SmartFarmMiniDb_log`.

## Fresh clone restore and baseline guards

Created the unique clone `SmartFarmMiniDb_Phase5Clone_20261208_7c8a4d5392d54d78b9d843a9c8af04d4` with separate files:

- `C:\Users\Lenovo\SmartFarmMiniDb_Phase5Clone_20261208_7c8a4d5392d54d78b9d843a9c8af04d4.mdf`
- `C:\Users\Lenovo\SmartFarmMiniDb_Phase5Clone_20261208_7c8a4d5392d54d78b9d843a9c8af04d4_log.ldf`

Before restore, terminating PowerShell guards checked the backup hash, disk free space, database-name collision, MDF/LDF path collisions, exact named instance/runtime identity, source DB identity/files/state, source eight-row history and no active source requests/transactions. Restore used the existing backup and explicit `MOVE` targets, with `CHECKSUM, RECOVERY`; it did not use `WITH REPLACE`. SQLCMD returned exit code 0 and `RESTORE DATABASE successfully processed 1818 pages`.

Immediately after restore the clone was ONLINE, had exactly eight history records through #8, and had no `Cameras`, `CameraSnapshots`, or `IrrigationEvaluationHistory` objects or #10 columns. Full bidirectional common-column comparisons between live and fresh clone returned zero differences for `AspNetUsers`, `Devices`, `SensorReadings`, `DeviceCommands`, `RefreshTokens`, `IrrigationRules`, and `IrrigationLogs`. Counts matched: 3 users, 3 devices, 25,531 readings, 5 commands; all five commands remained `START_PUMP`/Pending.

## Source hashes and exact EF update

Migration source hashes from the recorded Phase 4 readiness manifest were rechecked in this worktree and matched:

- #9 `20261205100738_AddCameraMonitoring.cs`: `90602E345EE36E48FFE5A6CD6CE8F9D5644B905804729AD8E92528D948FA3E67`.
- #10 `20261207120000_AddManualIrrigationSafety.cs`: `187C75574B4245D1A5A57E13B93632493009E0729DFADFADBB7AF86E77EABAC5`.
- #11 `20261207142449_AddAutomaticIrrigationEvaluationHistory.cs`: `B768BC94A742705AA0CF71B922F0766771102885BA438A8B5FCF94E5985A3CE9`.
- Existing generated #8→#11 SQL hash remains `2B0C95C46BA4E2731430C920CCE3C0E5EDEF1329E2658855B829DE87912480BB`; it was not used for this run. EF Core used per-operation SQL execution, avoiding the batch-compilation issue documented in the earlier incident chronology.

Immediately before the EF command, a terminating SQL guard rechecked the exact fresh clone name, current LocalDB runtime identity, ONLINE state, MDF/LDF targets, exactly eight history rows ending at #8, absence of #9–#11 artifacts, and no clone writer/transaction. It also checked preconditions for the unique irrigation-rule/session indexes. Guard returned `PHASE5_EF_PREFLIGHT_PASS`.

The command was run from the approved worktree root with an explicit Integrated Security connection override; it did not rely on appsettings or User Secrets:

```powershell
dotnet ef database update 20261207142449_AddAutomaticIrrigationEvaluationHistory `
  --project backend/SmartFarm.Infrastructure/SmartFarm.Infrastructure.csproj `
  --startup-project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj `
  --context SmartFarmDbContext `
  --connection "Server=(localdb)\MSSQLLocalDB;Database=SmartFarmMiniDb_Phase5Clone_20261208_7c8a4d5392d54d78b9d843a9c8af04d4;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
```

EF output applied exactly #9, #10, and #11 and ended with `Done.`; the PowerShell wrapper checks `$LASTEXITCODE` and would throw on a nonzero result. A subsequent explicitly pinned no-op update to #11 printed `No migrations were applied. The database is already up to date.` and `EF_NOOP_EXITCODE=0`.

## Phase 5 post-verification

- Clone history: exactly 11 records, all ProductVersion `10.0.13`; latest is `20261207142449_AddAutomaticIrrigationEvaluationHistory`.
- EF `migrations list` with the clone-only connection returned all 11 applied migrations. `migrations has-pending-model-changes` returned `No changes have been made to the model since the last migration.`
- Schema verified: lease and expiry fields/index from #7; Camera/Snapshot tables and owner-scoped constraints from #9; idempotency/manual irrigation columns, defaults, filtered unique indexes and FK from #10; evaluation history, dry-run-only CHECK constraint, restrictive FKs and indexes from #11.
- Data counts: Users 3, Devices 3, SensorReadings 25,531, DeviceCommands 5, RefreshTokens 50, IrrigationLogs 0, IrrigationEvaluationHistory 0.
- Full bidirectional common-column `EXCEPT` comparisons for the seven source tables above returned **0 differences** in both directions. Existing five commands remain Pending `START_PUMP`; no lease, idempotency or irrigation-log references were assigned.
- `DBCC CHECKDB` completed through bounded .NET SqlClient. `DBCC CHECKCONSTRAINTS` returned no violations. No other clone DB locks remained.
- A first shell-based DBCC invocation did not return through the command-session bridge; the agent stopped only its own read-only session, verified there was no active clone request, then reran bounded DBCC through SqlClient. No migration or database transaction remained active.
- Final live-only readback still showed 8 history rows, unchanged business counts, the same original MDF/LDF paths, and no #9–#11 objects. The earlier Phase 4 rehearsal clone and all backups were preserved.

## Phase 5 verdict and next approval

| Check | Result |
|---|---|
| Existing backup hash/verify | PASS |
| Strict fresh clone restore/baseline | PASS |
| EF migrations #9–#11, clone only | PASS |
| 11 history records/schema/model drift | PASS |
| DBCC/integrity and no active clone lock | PASS |
| Business data/command preservation | PASS |
| Live `SmartFarmMiniDb` modified | NO — unchanged at #8 |
| Independent QA rerun by another agent | Not claimed by this database agent |

**Final Phase 5 status:** `FRESH_CLONE_REHEARSAL_PASS / LIVE_DB_UNCHANGED`. The existing backup and both rehearsal clones remain preserved. A separate explicit authorization and maintenance window are still required before any migration or history adoption on live `SmartFarmMiniDb`.
