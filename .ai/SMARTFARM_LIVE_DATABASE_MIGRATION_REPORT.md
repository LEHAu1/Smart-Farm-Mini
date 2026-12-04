# Smart Farm Mini — Live Development Database Migration Report

**Ngày:** 04/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration`
**HEAD trước khi cập nhật tài liệu:** `489113e22cea4ff80760ee72e855825661578535`

## Trạng thái nghiệm thu hiện hành — cập nhật sau migration (04/12/2026)

Sau khi migration/runtime recovery hoàn tất, Browser MCP đã kiểm tra Development: fresh login, Dashboard, thiết bị/cảm biến, SignalR, realtime, refresh persistence, logout, protected routes và re-login đều PASS (14/14 acceptance cases). SQL/health tiếp tục xác nhận `SmartFarmMiniDb`, telemetry mới, đủ 7 migration records và cờ command creation/dispatch/ACK đều tắt. Xem `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`.

**Verdict hiện hành:** `LIVE_DATABASE_MIGRATION_PASS`; `DEVELOPMENT_RUNTIME_READY`; `AUTH_VERIFIED`; `READY_FOR_PR` (chưa push/PR trong thời điểm ghi nhận); `ACTUATOR_CONTROL: NO-GO`.

## Kết luận tại thời điểm hoàn tất migration — historical snapshot

Các trạng thái dưới đây ghi lại điều kiện ngay sau migration, trước khi Browser acceptance hoàn tất. Không xóa snapshot cũ; trạng thái mới nhất nằm ở trên.

- **LIVE_DATABASE_MIGRATION_PASS** — sáu migration đã được guarded adoption; migration lease thứ bảy chạy qua EF Core trên đúng database đã duyệt.
- **DEVELOPMENT_RUNTIME_READY** — health Ready, MQTT TLS/8883 Connected, telemetry GrantedQoS1 và dữ liệu mới được lưu sau restart; command creation/dispatch false, ACK subscription tắt.
- **AUTH_VERIFICATION_PENDING** — Browser MCP bridge không kết nối được; không có kiểm thử fresh login sau migration.
- **READY_FOR_PR: BLOCKED** — còn AUTH chưa xác minh và một cài đặt Development đặt sai section cần xử lý riêng; không push/merge.
- **ACTUATOR_CONTROL: NO-GO** — không publish command, không bật pump/relay, không flash firmware.

## 1. Preflight và maintenance

Backend được dừng graceful bằng Ctrl+C. Xác minh trước backup: không có listener cổng 5205, không còn process WebAPI, SQL Server không có user session ứng dụng khác. Vite ở 5173 không ghi trực tiếp vào DB.

Target được xác minh qua `(localdb)\MSSQLLocalDB`, machine `LAPTOP-UKV16E8V`, database `SmartFarmMiniDb`, MDF `C:\Users\Lenovo\SmartFarmMiniDb.mdf`, LDF `C:\Users\Lenovo\SmartFarmMiniDb_log.ldf`. LocalDB runtime pipe suffix đã đổi từ `LOCALDB#FC292611` sang `LOCALDB#15DC4EA6` sau lần khởi động LocalDB; named instance vẫn là `MSSQLLocalDB`, machine và file identity khớp adoption guards.

Maintenance baseline sau khi dừng writer; số readings ổn định trong khoảng kiểm tra 10 giây:

| Kiểm tra | Baseline |
|---|---:|
| User tables, chưa có EF history | 13 |
| Users | 3 |
| Devices | 3 |
| SensorReadings | 8.460 |
| DeviceCommands | 5, tất cả Status=Pending (1) |
| RefreshTokens | 34 |
| Lease/expiry columns | 0/4 |
| Disk C: free | khoảng 13,4 GiB |

Device `FARM-ESP32-001` tồn tại, active; trạng thái online là snapshot chỉ, không được dùng làm guard. Historical reading count chỉ là maintenance baseline, không phải deployment guard cố định.

## 2. Backup và rollback readiness

- Backup COPY_ONLY/CHECKSUM: `C:\Users\Lenovo\SmartFarmMiniDb_LiveMigration_20261204_3c9e20b2.bak`
- Kích thước: 9.228.288 bytes; SQL Server đã xử lý 1.114 pages.
- `RESTORE VERIFYONLY ... WITH CHECKSUM`: PASS, backup set hợp lệ.
- `RESTORE FILELISTONLY`: PASS; logical files trỏ tới đúng MDF/LDF nguồn.
- SHA-256: `038E061B266FBC01712F88653D5F03FC805D71587048E4968951AE7A0344CE87`
- Backup được giữ ngoài repository. Không thực hiện restore trên database live và không dùng `WITH REPLACE`.

Rollback artifact đã được checksum/verify; quy trình hồi phục là dừng writers và khôi phục backup theo runbook có xác nhận database/file identity. Bản backup mới này không được restore thử trong lượt này; khả năng restore đã được kiểm chứng trong rehearsal clone trước đó.

## 3. Adoption sáu migration đầu

SHA-256 của source `database/scripts/06_PrepareProductionMigrationHistoryAdoption.sql` vẫn là `74C9D1D4ED0F46916AAA378657B846277B03E524073A5390AB26A509B4487157`, bằng hash đã review. Preflight mặc định `@ApplyAdoption=0` trả `PREFLIGHT_PASS_NO_CHANGES`, fingerprint `C29B18EA5DC8D5EFBE06E4E1008CB2CAE325D4FD78C984F9F4AC84E6C4248275`; tất cả guards, `DBCC CHECKCONSTRAINTS`, index/constraint và data preconditions đạt.

Bản chạy tạm ngoài repository chỉ đổi `@ApplyAdoption` thành `1` và điền approval reference; các nội dung/guards khác được byte-compare sau khi đảo ngược đúng hai substitutions. Candidate SHA-256: `656C82B69EF12BD3B7255C1150ABE24925A74C92B3FAA06C1095FF07EA355544`.

Kết quả adoption: `ADOPTED`, đúng sáu IDs đầu, ProductVersion `10.0.13`, normalized schema fingerprint vẫn `C29B18EA…C4248275`. Không replay `InitialCreate_v2`; không sửa bảng hoặc dữ liệu nghiệp vụ.

## 4. Migration thứ bảy và hậu kiểm database

Trước EF update, kiểm tra lại ngay trên connection target: đúng `SmartFarmMiniDb`, machine/file path đúng, đúng sáu history rows, chưa có lease columns và không có writer session khác. Generated SQL SHA-256 `AF6A7B457052BE18571C41AE130A43AA1D04DD56A4DA766C2A132A3A15F47A5E` chứa duy nhất thay đổi migration `20261125012849_AddDeviceCommandDispatchLeases`; không chứa replay `InitialCreate_v2`.

`dotnet ef database update` được pin rõ bằng `--connection` tới `(localdb)\MSSQLLocalDB;Database=SmartFarmMiniDb`, đích chỉ định tường minh là `20261125012849_AddDeviceCommandDispatchLeases`. Log EF xác nhận chỉ migration này được áp dụng.

Hậu kiểm:

- Chính xác 7 migration records, IDs từ `20261105051702_InitialCreate_v2` tới `20261125012849_AddDeviceCommandDispatchLeases`; ProductVersion `10.0.13`.
- 14 user tables gồm 13 bảng nghiệp vụ và `dbo.__EFMigrationsHistory`.
- `DispatchAttemptCount int NOT NULL DEFAULT 0`; `DispatchLeaseOwnerId uniqueidentifier NULL`; `DispatchLeaseUntilUtc datetimeoffset(7) NULL`; `ExpiresAtUtc datetimeoffset(7) NOT NULL`.
- `IX_DevCmds_DispatchLease` enabled, key order: `DeviceId, Status, DispatchLeaseUntilUtc, CreatedAtUtc`.
- 5/5 commands có `ExpiresAtUtc = CreatedAtUtc + 10 phút`, đã quá hạn; attempts vẫn 0, lease null, Status vẫn Pending (1). Không command nào bị xóa, publish hoặc đổi status.
- Trước khi Backend restart, counts và fingerprints khớp baseline cho Users (3), Devices (3), SensorReadings (8.460), DeviceCommands (5), RefreshTokens (34). Checksum fingerprints không phải bằng chứng mật mã, nhưng counts và đối chiếu schema khớp.
- `dotnet ef migrations list` trả đủ bảy IDs đã áp dụng; `has-pending-model-changes` báo không có model drift.

## 5. Development runtime recovery — migration-time snapshot (historical)

Backend được chạy bằng launch profile `http` trên cổng 5205, pin connection tới SmartFarmMiniDb. User Secret có key `Mqtt:Password`; giá trị không được đọc ra output hoặc report. Effective runtime: EMQX TLS port 8883, principal `smartfarm_backend`, telemetry filter `smartfarm/device/FARM-ESP32-001/telemetry`, ACK filter rỗng, command dispatch false và command creation false.

`/health/ready`: `Ready`; database `SmartFarmMiniDb` Ready; MQTT `Connected`; TLS true; telemetry `GrantedQoS1`; `telemetryReady=true`; device đã đăng ký/active; command creation/dispatch false; ACK subscription false. `/health/live` trả 200.

Sau restart, telemetry từ ESP32 thực tế được ghi vào SQL: count tăng từ 8.460 lên 8.511 trong các lần hậu kiểm. Thiết bị `FARM-ESP32-001` online với LastSeen mới; mẫu gần nhất gồm AirTemperature 24,6°C, AirHumidity 72,7% và WaterLevel 100%. Các readings mới giải thích fingerprint/count SensorReadings khác baseline; fingerprint commands và các bảng còn lại vẫn khớp.

Backend heartbeat worker ban đầu tự đánh dấu một device stale offline, rồi MQTT telemetry cập nhật lại trạng thái online. Không có thao tác sửa IsOnline bằng SQL.

Frontend Vite vẫn chạy cổng 5173; HTTP GET `/` và `/dashboard` đều trả 200 với SPA HTML. Chrome Browser MCP trả lỗi `privileged native pipe bridge is not available; browser-client is not trusted`; không thử vượt trust boundary. Vì vậy Dashboard render, SignalR UI, refresh persistence và fresh login sau migration **NOT VERIFIED** trong lượt này.

## 6. Regression, QA và giới hạn

- Backend unit suite: **188 passed, 16 skipped, 0 failed** (exit code 0). 16 SQL integration tests opt-in được skip; không chạy lại vì source không thay đổi và lần rehearsal trước đã chạy 16/16 trên fixtures riêng.
- Frontend source không thay đổi; test/typecheck/build gần nhất trước lượt này là 80 tests PASS, typecheck/build PASS; không chạy lại.
- `git diff --check`: PASS sau cập nhật, đã chạy final diff check ngay trước commit tài liệu.
- Independent database verification: cùng một hậu kiểm SQL độc lập xác nhận history, columns/index, fingerprints, command status/expiry và telemetry persistence. Browser QA độc lập bị BLOCKED do bridge.
- EF vẫn có warning hiện hữu về `DeviceCommand.Status` database default thiếu sentinel; chưa thay source trong migration task.
- Finding cấu hình: `appsettings.Development.json` đặt `CommandCreationEnabled=false` bên dưới `Mqtt`, trong khi DI đọc `CommandQueue:CommandCreationEnabled`. Runtime lần này được khởi chạy với explicit environment override `CommandQueue__CommandCreationEnabled=false`; health xác nhận false. Một lần khởi động Development khác không có override có thể không giữ được giá trị này. Cần sửa cấu hình trong thay đổi code riêng trước khi coi startup mặc định an toàn.
- 16 SQL integration tests không chạy trong lượt post-migration; không có source changes. Không truy cập database khác, không publish MQTT command, không flash firmware, không tác động actuator.

## 7. Git và việc còn lại — migration-time snapshot (historical)

Không có source/migration changes phát sinh. Tài liệu được cập nhật: báo cáo này, `.ai/PROGRESS.md`, `.ai/BACKLOG.md` và `.ai/SMARTFARM_DATABASE_RECONCILIATION_PLAN.md`. Tài liệu được commit local sau final diff/secret checks. Không push/merge.

Việc còn lại: xác minh fresh login/Dashboard khi Browser MCP hoạt động; sửa binding `CommandQueue__CommandCreationEnabled` cho Development mặc định; giữ pump/relay disabled; chưa hiệu chuẩn soil moisture vật lý. ACTUATOR_CONTROL vẫn NO-GO.

### Ghi chú hiệu chỉnh sau configuration hotfix (04/12/2026)

Phần finding cấu hình ở trên là snapshot trước hotfix. Source sau hotfix bind `CommandQueue:CommandCreationEnabled` từ section `CommandQueue`; giá trị mặc định là false. Appsettings và launch profiles Development đều ghim creation=false, dispatch=false, ACK filter rỗng. Vì vậy các câu trong mục 7 về việc “cần sửa binding” đã được giải quyết; authentication và kiểm tra vật lý vẫn là việc riêng chưa hoàn tất.
