# Smart Farm Mini — Kế hoạch đối soát EF Core migration

> **Cập nhật 04/12/2026:** live migration trên `SmartFarmMiniDb` đã hoàn tất: sáu history records được adopted bằng guarded script sau preflight/backup; migration `20261125012849_AddDeviceCommandDispatchLeases` được áp dụng bằng EF. Có đúng bảy history records, lease schema/index đã xác minh, dữ liệu nghiệp vụ khớp baseline và runtime telemetry đã phục hồi. Xem [.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md](SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md). Các phần dưới đây là snapshot/pre-deployment plan lịch sử; không dùng các trạng thái “chưa migrate” cũ làm trạng thái hiện tại.

**Cập nhật:** 04/12/2026 (Asia/Saigon)
**Trạng thái tại thời điểm lập kế hoạch 02/12:** `DATABASE_REHEARSAL_READY`; khi đó chưa thực hiện backup/restore/rehearsal. Trạng thái hiện tại được cập nhật trong báo cáo diễn tập ngày 03/12 ở banner phía trên.

## 1. Phạm vi và preflight chỉ đọc

- SQL Server: `(localdb)\MSSQLLocalDB`, instance `LAPTOP-UKV16E8V\LOCALDB#FC292611`.
- Database: `SmartFarmMiniDb`, trạng thái ONLINE, 13 bảng user.
- `dbo.__EFMigrationsHistory`: không tồn tại; không có custom history-table configuration. EF vì vậy xem migration chain chưa được áp dụng.
- Trạng thái telemetry tại lần SELECT cuối: `FARM-ESP32-001` active/online, 4.147 readings, mới nhất `2026-12-02T15:28:35.8409835Z`.
- `DeviceCommands`: 5 rows ở `Status=1`; không đọc payload/ID và không cập nhật.
- Identity key/token columns có độ rộng 128 ký tự; `DeviceCode` unique; các FK kiểm tra được enabled/trusted; device history dùng NO_ACTION/RESTRICT; sensor message index/check và Google auth filtered index tồn tại.
- Các SELECT diễn ra trong lúc Development MQTT đang nhận telemetry. Số reading/online state có thể đổi tự nhiên; không được dùng snapshot cũ làm exact-count guard cho lần triển khai.

Không có DDL/DML, migration, backup, restore hoặc thao tác DeviceCommands nào trong lần kiểm tra. Lệnh `dotnet ef migrations has-pending-model-changes` chỉ so model/snapshot và trả “No changes have been made to the model since the last migration”; không cập nhật database. EF vẫn phát cảnh báo cấu hình sentinel mặc định cho `DeviceCommand.Status`, cần review riêng trước khi thay đổi command flow.

## 2. Bảy migration hiện tại và schema thực tế

| Migration | Tác dụng chính | Phân loại trên SmartFarmMiniDb |
|---|---|---|
| `20261105051702_InitialCreate_v2` | Tạo baseline 13 bảng, PK/FK/index | **CONFLICTING** — các bảng đã tồn tại; replay `CreateTable` sẽ lỗi. SQL lineage có Identity widths/index/FK semantics khác bản initial EF. Không chạy `database update` từ đầu. |
| `20261113150000_SensorReadingCompatibilityFix` | `MessageId`, sensor FK restrict, filtered unique index, received/recorded check | **FULLY_PRESENT (schema effects)** — đã có các cột/index/check/FK tương ứng; migration đang pending và `Up` AddColumn không idempotent. |
| `20261122120000_AddGoogleAuthColumns` | Google auth columns, backfill `AuthProvider`, filtered unique index | **FULLY_PRESENT (schema effects)** — fields/index có sẵn; migration `Up` có guarded SQL. |
| `20261124120256_CanonicalSchemaAlignment` | Device soft-delete, constraints/index, đổi device-history FK sang restrict | **FULLY_PRESENT (schema effects)** — columns, checks, filtered indexes, FK semantics kiểm tra được trong schema. |
| `20261124120435_IdentityKeyAndSoftDeleteIndex` | Giới hạn Identity Login/Token key còn 128 chars, rebuild PK, soft-delete index | **FULLY_PRESENT (schema effects)** — widths 128 bytes/128 ký tự theo catalog, PK/index tồn tại. `Up` có guard `DATALENGTH` trước alter. |
| `20261124121439_RefreshTokenExpiryInvariant` | Check `ExpiresAtUtc > CreatedAtUtc` | **FULLY_PRESENT (schema effects)** — check constraint tồn tại. |
| `20261125012849_AddDeviceCommandDispatchLeases` | 4 lease/expiry columns, expiry backfill, lease index | **MISSING** — `DispatchAttemptCount`, `DispatchLeaseOwnerId`, `DispatchLeaseUntilUtc`, `ExpiresAtUtc` và `IX_DevCmds_DispatchLease` đều chưa có. |

Các phân loại “FULLY_PRESENT” chỉ mô tả kết quả schema nhìn thấy, **không chứng minh** migration history đã được ghi, đúng thứ tự migration, hay bản schema hiện tại được tạo bởi EF. SQL script lineage song song là nguồn gốc quan trọng; thiếu history khiến không thể suy ra thứ tự đã chạy.

`SmartFarmDbContextModelSnapshot` có đủ lease properties/index, và model drift check hiện không thấy thay đổi sau migration cuối. Điều đó không khắc phục việc live DB thiếu history hoặc lease schema.

## 3. Rủi ro riêng của migration thứ bảy

Migration lease sẽ:

1. Thêm `DispatchAttemptCount int NOT NULL DEFAULT 0`.
2. Thêm `DispatchLeaseOwnerId uniqueidentifier NULL` và `DispatchLeaseUntilUtc datetimeoffset NULL`.
3. Thêm `ExpiresAtUtc datetimeoffset NULL`, rồi backfill mọi row bằng `CreatedAtUtc + 10 phút` và đổi cột thành NOT NULL.
4. Tạo `IX_DevCmds_DispatchLease(DeviceId, Status, DispatchLeaseUntilUtc, CreatedAtUtc)`.

Năm command hiện hữu ở `Status=1` được backfill hết hạn theo tuổi command; migration không đổi status hoặc payload. Expiry theo `CreatedAtUtc` có thể khiến command cũ không còn eligible. Dispatcher hiện return trước cả truy vấn command khi `CommandDispatchEnabled=false`, và kiểm tra expiry trước publish khi được bật. Tuy vậy không bật dispatch cho đến khi rehearsal chứng minh migration, repository claim, expiry và concurrency behavior cùng nhau; firmware thực tế chưa được xác minh hỗ trợ command-ID deduplication.

## 4. Kế hoạch rehearsal trước đây — đã được thay thế

Các bước dưới đây mô tả trạng thái trước rehearsal ngày 03/12 và chỉ giữ làm lịch sử. Rehearsal đã hoàn tất; xem kết quả hiện tại tại [.ai/SMARTFARM_DATABASE_REHEARSAL_REPORT.md](SMARTFARM_DATABASE_REHEARSAL_REPORT.md).

**Chưa tạo backup, clone hoặc database mới.** Trước khi bắt đầu rehearsal, cần xác nhận phạm vi backup/restore và có operator approval riêng cho các thao tác ghi trên disposable clone.

### Giai đoạn A — Backup và clone cô lập

1. Chốt maintenance/telemetry writer policy cho snapshot; nếu cần, dừng writer chỉ sau phê duyệt riêng. Không dừng tự động.
2. Tạo backup mới `COPY_ONLY, CHECKSUM` của đúng `SmartFarmMiniDb`; kiểm tra đường dẫn không tồn tại, quyền SQL Server, dung lượng, kết quả `RESTORE VERIFYONLY` và `FILELISTONLY`.
3. Restore vào database clone có tên duy nhất, MDF/LDF riêng; abort nếu DB/file path đã tồn tại hoặc DB_NAME/server không khớp.
4. Trên clone, ghi snapshot counts Users, Devices, SensorReadings, DeviceCommands, RefreshTokens; ghi `DeviceCode`, owner IDs đã hash/ẩn trong report, FK/index/check metadata. Không truy vấn hoặc in payload/token/password.
5. Giữ MQTT/Backend test clone tắt hoặc MQTT disabled, command creation/dispatch false; không kết nối physical broker/ESP32.

### Giai đoạn B — Đối soát sáu schema effects

1. Đối chiếu bản clone mới với preflight schema/fingerprint mới nhất và mọi script SQL lineage.
2. Review lại SHA-256 hiện hành của guarded adoption script `database/scripts/06_PrepareProductionMigrationHistoryAdoption.sql` và hồ sơ QA trước; script lịch sử này chỉ bao phủ sáu migration đầu, không bao gồm lease migration mới.
3. Nếu exact script vẫn được chọn, chỉ diễn tập trên clone sau khi QA xác nhận mọi precondition; không tự viết/chèn history records thủ công và không replay `InitialCreate_v2`.
4. So sánh business schema/data trước/sau: tables, column types/nullability/defaults, PK/FK/delete action, checks, unique/filtered indexes. Bắt buộc giải thích mọi khác biệt, kể cả thứ tự index columns.

### Giai đoạn C — Migration thứ bảy trên clone

1. Sau khi sáu migration lineage đã được xử lý theo quy trình đã QA, chạy migration lease bằng EF trên clone only.
2. Xác nhận đủ bốn columns, default/backfill, index, history ID thứ bảy và no model drift.
3. So sánh `SensorReadings`, Users, Devices, DeviceCommands và FK liên quan trước/sau. Kỳ vọng chỉ thay đổi lease schema và bốn cột lease/expiry trên DeviceCommands; kiểm tra mọi `ExpiresAtUtc` bằng `CreatedAtUtc+10m`, không đổi 5 command status.
4. Chạy repository/SQL lease tests trên fixture clone: atomic concurrent claims, process recovery, lease expiry, late/lost ACK, expired command, stale heartbeat; fake publisher, 0 broker/hardware command publish.
5. Khởi động API smoke trên clone chỉ khi config DB pin đúng clone, MQTT disabled và command flags false; xác minh CRUD/health, không chạy lệnh ngoài clone.
6. QA độc lập chạy lại migration rehearsal và semantic schema comparator giữa clean bootstrap (toàn bộ 7 migrations) và existing-schema clone.

## 5. Rollback và triển khai tương lai

- **Trong rehearsal:** nếu guard/test fail, dừng và giữ clone để phân tích; không chạy `Down` để “sửa” nguồn. Chỉ xóa clone/artifacts khi có phê duyệt cụ thể.
- **Nếu rehearsal thành công:** lưu backup identity/hash, restore logs, before/after counts, schema fingerprints, command-expiry results, test/TRX và QA evidence.
- **Database thật:** chưa có quyền triển khai. Không áp script, không `dotnet ef database update`, không chèn history. Một kế hoạch live cần maintenance window riêng, dừng writer có chủ đích, backup mới, exact DB/MDF/LDF guards, dry-run, phê duyệt cuối và hậu kiểm. Rollback ưu tiên restore backup ra database riêng/cutover đã phê duyệt; không chạy migration `Down` mù quáng.

## 6. Blockers / approvals tại thời điểm 02/12 — đã lỗi thời

Danh sách dưới đây là snapshot trước rehearsal, không phải blocker hiện tại cho clone rehearsal. Các blocker live và auth hiện tại được ghi ở báo cáo rehearsal mới.

- Fresh backup/restore/clone rehearsal cần phê duyệt riêng trước khi tạo hoặc ghi database clone.
- Migration #7 còn chưa được rehearsal trên bản sao mới; prior six-migration rehearsal không bao phủ nó.
- Năm command có expiry mới sẽ thành stale/expired theo migration; dispatcher giữ `Pending`, nên cần review semantics trước khi cho phép command control.
- `SmartFarmMiniDb` đang nhận telemetry. Các count phải snapshot lại ngay trước bất cứ maintenance/rehearsal; không lấy số hiện tại làm giá trị cố định.
- Không thay đổi SmartFarmMiniDb, history, DeviceCommands, MQTT, firmware hay phần cứng trong giai đoạn này.
