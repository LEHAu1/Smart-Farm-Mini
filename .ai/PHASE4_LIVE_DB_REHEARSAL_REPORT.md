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
