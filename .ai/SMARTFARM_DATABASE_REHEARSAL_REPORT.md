# Smart Farm Mini — Báo cáo diễn tập EF Core database migration

**Ngày:** 03/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration`
**SQL Server:** `LAPTOP-UKV16E8V\LOCALDB#FC292611`
**Nguồn:** `SmartFarmMiniDb`
**Clone rehearsal:** `SmartFarmMini_Reconcile_20261203_15a5c6af`
**Clean bootstrap:** `SmartFarmMini_CleanBootstrap_20261203_259acd65`

## Verdict

- **DATABASE_REHEARSAL_PASS** — backup mới được xác minh, clone được restore, sáu migration history records được adoption bằng script guard clone-specific, migration #7 chạy bằng EF, schema/data hậu kiểm và QA độc lập PASS.
- **LIVE_DATABASE_MIGRATION_READY: BLOCKED** — không có thay đổi nào lên `SmartFarmMiniDb`; triển khai live vẫn cần phê duyệt riêng và preflight/backup mới ngay trong maintenance window. Năm command cũ sẽ vẫn mang trạng thái Pending nhưng hết hạn sau backfill.
- **DEVELOPMENT_FINALIZED: AUTH_VERIFICATION_PENDING** — Development telemetry/runtime đã hoạt động; fresh login chưa xác minh được. Chrome bridge không kết nối được nên không dùng công cụ khác để vượt giới hạn. Cần operator tự đăng nhập và cung cấp xác nhận/bằng chứng không chứa credential.

## 1. Backup và cô lập database

Preflight xác nhận nguồn đúng LocalDB, ONLINE, 13 bảng nghiệp vụ, không có `dbo.__EFMigrationsHistory`; có 5 DeviceCommands ở `Status=1`. Không dừng Development Backend/telemetry writer.

| Hạng mục | Kết quả |
|---|---|
| Backup | `C:\Users\Lenovo\SmartFarmMiniDb_Reconcile_20261203_15a5c6af.bak` |
| Backup mode | `COPY_ONLY`, `CHECKSUM`; hoàn tất 1.106 pages |
| `RESTORE VERIFYONLY` | PASS — “The backup set … is valid” |
| `RESTORE FILELISTONLY` | PASS — xác nhận hai logical files `SmartFarmMiniDb`, `SmartFarmMiniDb_log` |
| Backup SHA-256 | `F8F6B621C9A53B5A786FB7B3B7297B1BEE3399F1B6843BBC495E3055EC88950D` |
| Clone MDF/LDF | `C:\Users\Lenovo\SmartFarmMini_Reconcile_20261203_15a5c6af.mdf`; `C:\Users\Lenovo\SmartFarmMini_Reconcile_20261203_15a5c6af_log.ldf` |
| Clone restore | PASS; không dùng `WITH REPLACE`; DB ONLINE và identity/file guards khớp |

Không xóa backup, clone hay SQL test fixture. Hai fixture mới do SQL integration tests tạo và giữ lại: `SmartFarmLeaseIT_61da5bdbd8f340549d12579b1a98039f` và `SmartFarmLeaseIT_ce52d0130cde4b2da7d24caca0222041`.

## 2. Migration lineage và adoption

Script gốc `database/scripts/06_PrepareProductionMigrationHistoryAdoption.sql` có SHA-256 `74C9D1D4ED0F46916AAA378657B846277B03E524073A5390AB26A509B4487157`. Script gốc ghim tên, MDF/LDF và fingerprint của DB live, vì vậy **không chạy nguyên trạng trên clone**. Hai bản tạm rehearsal chỉ thay đổi các guard identity sang DB clone; fingerprint schema vẫn giữ nguyên. Preflight clone hash: `2A2021F34B8A248BC96CEB6BC4D5C5D65FC4EF342DAD5FAE57EE2BCB085FF51D`; apply clone hash: `DC1F2098D0B96E0186E262BCAC161D60FAB6B18F7DA8B2ABA4DB20575784F7E1`. Bản live không được dùng hai hash clone này.

Preflight clone trả `PREFLIGHT_PASS_NO_CHANGES`, fingerprint sáu-migration `C29B18EA5DC8D5EFBE06E4E1008CB2CAE325D4FD78C984F9F4AC84E6C4248275`; kiểm tra defaults, `DeviceCode` uniqueness, Google subject uniqueness, FK/check trusted state và `DBCC CHECKCONSTRAINTS` đều đạt. Guard chạy trong transaction, có application lock và đối chiếu đủ sáu ID. Không replay `InitialCreate_v2`.

| Migration | Trạng thái trên clone sau rehearsal | Bằng chứng |
|---|---|---|
| `20261105051702_InitialCreate_v2` | Adopted sau schema match | Không replay `CreateTable`; clean bootstrap chứng minh migration vẫn tạo được DB rỗng |
| `20261113150000_SensorReadingCompatibilityFix` | Adopted | Schema effects hiện diện và guard/fingerprint pass |
| `20261122120000_AddGoogleAuthColumns` | Adopted | Cột/index/backfill lineage được guard xác nhận |
| `20261124120256_CanonicalSchemaAlignment` | Adopted | Soft-delete, checks, indexes và FK semantics khớp |
| `20261124120435_IdentityKeyAndSoftDeleteIndex` | Adopted | Identity widths/keys và soft-delete index khớp; length/data guard pass |
| `20261124121439_RefreshTokenExpiryInvariant` | Adopted | Check constraint expiry khớp |
| `20261125012849_AddDeviceCommandDispatchLeases` | Applied bằng `dotnet ef database update` | Bốn lease/expiry columns, index và history record thứ bảy được xác minh |

Sau adoption có đúng sáu history rows, ProductVersion `10.0.13`. EF migration #7 chạy với connection string explicit chỉ vào clone, `--no-build` do Backend Development đang giữ các DLL; MQTT được override disabled, creation/dispatch false, ACK filter rỗng. Lần build trước đó thất bại vì DLL lock và không apply migration; lần `--no-build` sau đó áp dụng thành công. `dotnet ef migrations has-pending-model-changes` báo không có model changes; `dotnet ef database update` lần hậu kiểm trả no-op, “database is already up to date.”

## 3. Dữ liệu và hiệu ứng của migration #7

Snapshot clone ngay trước migration: Users **3**, Devices **3**, SensorReadings **8.448**, DeviceCommands **5**, RefreshTokens **34**. Sau migration, cả năm counts giữ nguyên. Reading aggregate fingerprint trước/sau là `2060788273`; command business aggregate fingerprint trước/sau là `-277786052` (checksum tính trên Payload nhưng nội dung payload không được trả về hoặc xem). Đây là `CHECKSUM_AGG/BINARY_CHECKSUM`, hữu ích để đối chiếu rehearsal nhưng **không phải bằng chứng mật mã không va chạm**.

Hậu kiểm migration #7:

- `__EFMigrationsHistory`: **7** records, IDs #1–#7, ProductVersion `10.0.13`.
- `DispatchAttemptCount int NOT NULL DEFAULT 0`: có; cả 5 rows có attempts bằng 0.
- `DispatchLeaseOwnerId uniqueidentifier NULL`, `DispatchLeaseUntilUtc datetimeoffset NULL`: có; lease chưa được claim.
- `ExpiresAtUtc datetimeoffset NOT NULL`: có; 5/5 giá trị bằng `CreatedAtUtc + 10 phút`.
- `IX_DevCmds_DispatchLease`: enabled, ordered keys `DeviceId`, `Status`, `DispatchLeaseUntilUtc`, `CreatedAtUtc`.
- Năm commands giữ `Status=1` (Pending), không bị xóa hoặc publish; **5/5 đã hết hạn**. Expiry khiến chúng không eligible để dispatch dù status còn Pending. Không bật dispatcher và không thay đổi command rows trên DB thật.

Independent QA xác nhận lại bằng SELECT-only. Không có MQTT broker connection/publish, actuator action hay firmware flash trong rehearsal.

## 4. Clean bootstrap và semantic schema comparison

Database rỗng `SmartFarmMini_CleanBootstrap_20261203_259acd65` được tạo riêng với MDF/LDF riêng, ban đầu có 0 bảng. `dotnet ef database update` chạy toàn bộ migrations #1–#7. Kết quả: 14 user tables (13 business + EF history), đủ bảy history records; Users/Devices/Readings/Commands đều 0.

So sánh catalog giữa clone reconciled và clean bootstrap bao gồm tables, column types/lengths/nullability/collation/defaults, PK, FK và delete actions, checks, index uniqueness/filter/key order/includes. Cả hai có 207 signature records. So sánh thô có 58 metadata rows khác nhau (21 cột default, 8 index definitions, tính hai phía); không có khác biệt ở table set, types, lengths, nullability, column collation, PK/FK/check constraints hay business uniqueness/filter semantics. Normalized schema fingerprint độc lập sau các equivalence rules được review: **`94382E3F4F876A26F1FED710741CE2F7C838B8542F895CC87E60381F95D261A0`** trên cả hai DB.

Các khác biệt được phân loại, không che đi:

1. **Defaults (21 cột):** clone legacy có `NEWID()` DB defaults trên 10 GUID IDs; clean migration không có DB default vì entity/Identity tạo GUID phía ứng dụng. Nếu bỏ qua việc sinh ID phía ứng dụng và insert SQL trực tiếp không truyền `Id`, hành vi hai schema khác nhau. Các 11 default hằng cho bit/tinyint/int có cách biểu diễn SQL khác (CAST/ngoặc) nhưng cùng giá trị mặc định.
2. **DeviceCode unique:** clone biểu diễn bằng unique index `IX_Devices_DeviceCode`, clean bootstrap bằng unique constraint/index `UQ_Devices_DeviceCode`; cùng bảo đảm mỗi DeviceCode duy nhất.
3. **Index ordering:** 6 secondary indexes có khác biệt ASC/DESC; key columns và uniqueness/filter giống nhau. Ảnh hưởng access path/query plan, không đổi tập dữ liệu hay tính duy nhất.
4. **Soft-delete lookup index:** clean bootstrap có thêm INCLUDE columns (`OwnerId`, `DeviceCode`, `Name`, `IsActive`, `IsOnline`) trên `IX_Devices_IsDeleted`; clone legacy chỉ có key `IsDeleted`. Đây là khác biệt covering/performance, không đổi kết quả truy vấn.

Vì các khác biệt được nêu rõ và fingerprint normalized khớp, schema tương thích cho đường đi EF của ứng dụng; schema không byte-for-byte giống nhau. Nếu yêu cầu parity vật lý/performance tuyệt đối, cần migration riêng được review trước triển khai live.

## 5. SQL integration tests và warning

- SQL integration opt-in: **16/16 PASS**, 0 failed/skipped trong lần chạy riêng; TRX: `%TEMP%\SmartFarmSqlIT-09bc3ab3669147619773eb7a3a7f1702\sql-integration.trx`.
- Có kiểm thử atomic/concurrent claims, duplicate prevention, lease recovery/expiry, expired/stale command, late/duplicate ACK, retry limits, telemetry validation/deduplication và ownership.
- Fixture dùng database `SmartFarmLeaseIT_<guid>` riêng, `Database.MigrateAsync()`, không kết nối SmartFarmMiniDb hoặc EMQX; fixture retained, không tự xóa.
- **Giới hạn:** test source không tạo `IMqttPublisher` fake hoặc assertion đếm publish. Vì không có MQTT client/publisher trong các test, không có broker publish nào được thực hiện; nhưng “zero publish count” không được đo bằng fake publisher.
- EF vẫn cảnh báo `DeviceCommand.Status` có DB default nhưng chưa khai báo sentinel. Source cho thấy constructor gán Pending=1, enum/database check chỉ cho phép 1–4; warning là rủi ro cấu hình đáng theo dõi, chưa có bằng chứng đây là bug, nên không sửa code trong rehearsal.

Backend regression riêng: **188 passed, 16 skipped, 0 failed**; 16 skip là SQL opt-in trước khi chạy riêng. SQL opt-in sau đó 16/16 pass. Build reference DLL bị lock bởi Development process nên test/build dùng `BuildProjectReferences=false`; không dừng Development telemetry writer.

## 6. Backend clone smoke

Backend process riêng PID **26996**, port `127.0.0.1:5207`, được chạy với connection string clone explicit; `Mqtt:Enabled=false`, `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`, ACK subscription disabled. `/health/ready`: databaseName đúng clone, database Ready, MQTT Disabled, device registered/active; `telemetryReady=false` là trạng thái mong đợi khi MQTT tắt. Swagger trả HTTP 200. Process smoke do rehearsal khởi động đã được dừng; Backend Development đang nhận telemetry không bị dừng.

Source audit không tìm thấy `Database.Migrate`, `MigrateAsync`, `EnsureCreated` hoặc `EnsureDeleted` trong startup WebAPI; migration chỉ chạy theo lệnh EF chủ động với connection string clone.

## 7. SmartFarmMiniDb vẫn nguyên trạng

SELECT-only hậu kiểm xác nhận `SmartFarmMiniDb` ONLINE, 13 user tables, **không có** `dbo.__EFMigrationsHistory`, **0/4** lease columns, 5 DeviceCommands và cả 5 vẫn `Status=1`; readings 8.448 tại thời điểm query. Command checksum/source bằng clone cùng baseline; schema normalized fingerprint vẫn là `C29B18EA5DC8D5EFBE06E4E1008CB2CAE325D4FD78C984F9F4AC84E6C4248275`. Counts readings có thể đổi tự nhiên theo telemetry; không xem count hiện thời là snapshot lịch sử cố định.

Không chạy migration, adoption, DDL/DML, backup restore vào, hoặc sửa business data trên `SmartFarmMiniDb`. Chỉ tạo backup đọc từ nguồn; mọi schema/data thay đổi có chủ đích diễn ra trên clone và clean bootstrap.

## 8. Independent QA

Independent verifier kết nối SELECT-only và xác nhận:

- Clone ONLINE, 7 history rows; 3 users, 3 devices, 8.448 readings, 5 commands; lease columns/defaults/index đúng.
- Clean bootstrap ONLINE, cùng bảy migrations và cùng lease schema.
- Normalized schema fingerprints trùng `94382E3F...261A0`.
- Năm commands clone còn Pending, cả năm đã expired theo expiry backfill; năm commands live còn Pending.
- SmartFarmMiniDb không có history/lease schema, 13 bảng; fingerprint sáu-migration baseline khớp `C29B18EA...8275`.
- Không trả về/hiển thị payload hoặc command ID trong QA; không sửa nguồn, không publish MQTT.

## 9. Fresh authentication và Development delivery

`/login` scene hotfix và Development telemetry là baseline đã được kiểm tra trước task này; login mới vẫn cần xác minh. Trong lượt này Chrome Browser MCP trả lỗi kết nối privileged bridge, và không dùng công cụ browser khác để vượt trust boundary. Trạng thái: **AUTH_VERIFICATION_PENDING**. Operator cần tự đăng nhập hợp lệ tại Development; không gửi password/autofill/JWT qua chat hoặc report.

Nhánh hiện tại là `feature/development-runtime-integration`, chứa bốn local commits từ đợt trước; rehearsal/report/plan có thay đổi tài liệu local chưa commit. Không push, merge hoặc tạo PR. Không thay đổi source code trong task này.

## 10. Kế hoạch live và rollback

Không thực hiện kế hoạch này trong lượt rehearsal.

1. Nhận phê duyệt riêng cho maintenance window/live schema write. Trước đó, xác định chính sách giữ telemetry và bảo đảm command creation/dispatch vẫn false. Không dừng telemetry writer nếu chưa được cho phép.
2. Ngay trong window, xác minh LocalDB/server/DB/MDF/LDF, DB online, schema fingerprint và migration history vẫn ở trạng thái dự kiến; kiểm tra DeviceCode/unique, identity widths/data guards, FK/check trust, counts và trạng thái/expiry commands. Counts sensor đọc lại tại chỗ vì telemetry vẫn tiếp diễn.
3. Tạo backup `COPY_ONLY, CHECKSUM` mới của đúng nguồn, `RESTORE VERIFYONLY`/`FILELISTONLY`, lưu SHA-256 và vị trí backup. Abort nếu bất kỳ guard/schema/fingerprint nào lệch.
4. Chạy adoption script live ở chế độ preflight-only trước. Với thao tác apply, tạo bản cuối có `@ApplyAdoption=1` và approval reference, vẫn giữ các guard live DB/path/fingerprint; QA độc lập review chính xác SHA-256 của bản đó trước khi chạy. Script chỉ ghi history sáu migration sau khi catalog/data guards pass; không replay initial migration.
5. Sau history sáu rows, chạy EF migration #7 với connection string được xác minh trực tiếp tới `SmartFarmMiniDb`, command flags false, không bật backend dispatcher. Hậu kiểm bảy history IDs, lease schema/default/index, expiry backfill, DeviceCommands status/payload checksum, users/devices/readings/refresh-token counts, FK/check trust và EF no-op/model drift.
6. Nếu adoption transaction thất bại, script rollback transaction tự động. Nếu migration #7 thất bại, dừng dịch vụ ghi theo phê duyệt, giữ log/backup và đánh giá trạng thái transaction; không chạy `Down` mù quáng.
7. Nếu cần rollback sau khi schema đã được commit, ưu tiên restore backup sang database mới với file riêng rồi cutover theo một phê duyệt riêng. Không restore đè, không `WITH REPLACE`, không sửa trực tiếp năm commands. Migration `Down` sẽ drop expiry/lease fields và không phải phương án rollback dữ liệu tốt.

### Blockers trước live deployment

- Cần phê duyệt live schema write và lịch maintenance riêng.
- Cần xác nhận chấp nhận hành vi: năm command Pending cũ sẽ tiếp tục Pending nhưng expired và không được dispatch; không chuyển status trong migration.
- Cần preflight/fingerprint/backup mới trong window; rehearsal không thay thế preflight live.
- Fresh login Development chưa xác minh do Chrome bridge/auth account.
- `DeviceCommand.Status` sentinel warning cần quyết định riêng nếu sau này có thay đổi command flow.
