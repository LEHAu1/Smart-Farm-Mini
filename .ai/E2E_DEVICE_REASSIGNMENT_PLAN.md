# Kế hoạch reassignment thiết bị E2E an toàn

Ngày lập: 26/11/2026 (Asia/Ho_Chi_Minh)  
Branch: `feature/iot-end-to-end-integration`  
**Trạng thái: CHỈ CHUẨN BỊ — chưa đăng ký target user, chưa chạy UPDATE reassignment.**

## 1. Kết quả database preflight (read-only)

Đã dùng `sqlcmd` với Windows Integrated Authentication trên LocalDB; chỉ chạy `SELECT`, không truy cập `SmartFarmMiniDb`.

| Kiểm tra | Kết quả |
|---|---|
| SQL Server instance | `LAPTOP-UKV16E8V\LOCALDB#EF965CAD` |
| `DB_NAME()` | `SmartFarmMini_E2E_20261125_9C4A` — khớp chính xác DB disposable được chỉ định |
| DeviceCode | `FARM-ESP32-001` xuất hiện đúng 1 hàng |
| DeviceId | `6816241C-4666-4B2B-B2DE-DA23796B4CC1` |
| OwnerId hiện tại | `05A9A1F0-0133-43B7-837E-FB8CA0F6B82D` |
| Owner email | `esp32-e2e-d8a1911bc57b464f811057731c600505@example.test` — khớp owner mong đợi |
| Trạng thái thiết bị | `IsActive=1` |
| SensorReadings tại preflight 04:22Z | Tổng 1.794; SensorType 2: 598, SensorType 3: 598, SensorType 5: 598 |
| Thời điểm snapshot đó | `2026-11-26T04:22:44.2043976Z` (11:22:44.204 +07:00) |

Lượt kiểm tra cuối lịch sử trước lần preflight §10 xác nhận cùng Server/DB, đúng 1 device row, DeviceId/OwnerId/email và `IsActive=1` không đổi tại `2026-11-26T04:26:00.1556277Z`; lúc đó readings count là 1.851. 26 giây sau, truy vấn theo từng loại tại `2026-11-26T04:26:26.5718619Z` cho tổng 1.860 (SensorType 2/3/5: 620 mỗi loại). Snapshot này đã được supersede bởi số liệu mới tại §10 và chỉ giữ làm lịch sử.

Số readings tăng giữa các truy vấn (1.698 → 1.752 → 1.794 → 1.851 → 1.860), nên DB đang nhận thêm dữ liệu trong lúc preflight. Owner/device identity không mismatch. Đây là bằng chứng phải dừng ingestion trong cửa sổ thực thi và chạy lại preflight ngay trước thao tác. Script khóa snapshot readings trong transaction và guard số lượng gần nhất; nếu count đã thay đổi, script dừng và rollback.

## 2. Owner hiện tại

Thiết bị đang thuộc đúng tài khoản E2E cũ theo email và OwnerId trong bảng trên. Không đăng nhập tài khoản này, không đặt lại mật khẩu, không thay đổi thiết bị và không cập nhật record bằng SQL/API trong bước chuẩn bị.

## 3. Đăng ký target account khi có phê duyệt riêng

API hiện hữu: `POST /api/Auth/register`, body gồm `userName`, `email`, `password`, `displayName`. Quy trình đề xuất:

1. Khởi động Backend E2E chỉ sau khi `/health/ready` xác nhận `databaseName=SmartFarmMini_E2E_20261125_9C4A`; nếu thiếu/sai DB name thì dừng.
2. Sinh email/username duy nhất với domain `example.test`; sinh mật khẩu ngẫu nhiên.
3. Lưu mật khẩu vào password manager/kho secret local trước khi gửi request. Không ghi credential/token vào source, shell history, log hoặc báo cáo. .NET User Secrets là lựa chọn local-only nhưng file secret được bảo vệ bởi user profile, không phải kho mã hóa chuyên dụng.
4. Gọi `POST /api/Auth/register`. Chỉ lấy `user.id` trong response; không in/log toàn bộ response vì có access/refresh token.
5. Xác minh ID bằng `GET /api/Auth/me` với access token giữ trong bộ nhớ tiến trình; đối chiếu `id` và email rồi bỏ token khỏi bộ nhớ khi xong.
6. Không coi đăng ký tài khoản là chuyển quyền thiết bị. Target ID/email chỉ được điền vào script sau khi account đã được tạo và xác minh.

**Tại thời điểm lập kế hoạch ban đầu, target chưa được tạo;** password/token chưa được sinh/lưu khi đó. Trạng thái tài khoản hiện tại được cập nhật ở §11.

## 4. Script transaction đã chuẩn bị (chưa chạy)

File: [E2E_DEVICE_REASSIGNMENT_DO_NOT_EXECUTE.sql](D:/GitHub/Smart%20Farm%20mini/Smart-Farm-Mini/.ai/E2E_DEVICE_REASSIGNMENT_DO_NOT_EXECUTE.sql)

Script có các chốt sau:

- So khớp `DB_NAME()` chính xác; sai DB thì `THROW` trước transaction.
- Mặc định dừng vì `@TargetOwnerId`/`@ExpectedTargetEmail` để `NULL` cho tới khi target được đăng ký và phê duyệt.
- Kiểm tra DeviceCode đúng một hàng, DeviceId cụ thể, OwnerId và email chủ cũ, thiết bị active/chưa soft-delete.
- Kiểm tra tài khoản nhận đúng ID/email, `EmailConfirmed=1`, không bị lockout; không có thuộc tính `IsActive` riêng trong `AppUser`.
- Dùng transaction `SERIALIZABLE`, khóa thiết bị/tài khoản/readings và `XACT_ABORT ON`.
- Chỉ cập nhật `Devices.OwnerId` và `UpdatedAtUtc`, với điều kiện cả DeviceId, DeviceCode, OwnerId cũ, active và chưa soft-delete.
- Bắt buộc `@@ROWCOUNT=1`; mọi sai lệch ném lỗi và tự rollback.
- Chụp/so sánh toàn bộ các cột SensorReadings trước/sau bằng `EXCEPT` hai chiều, không chỉ so tổng count.
- Guard tổng count và count theo từng SensorType so với snapshot preflight; distribution thay đổi thì dừng và rollback.
- Kiểm tra DeviceCode/DeviceId/owner mới sau update. Before/after evidence được buffer và chỉ trả về sau COMMIT.
- Không đụng tới các bảng command, không gửi MQTT, không chứa Admin bypass.

Script hiện guard `SensorReadings=1860` và distribution `(2,620), (3,620), (5,620)` theo snapshot mới nhất lúc 04:26:26Z. Snapshot đầy đủ các hàng được lấy bên trong transaction ngay trước UPDATE; phép so sánh toàn bộ hàng xác nhận reassignment không làm đổi lịch sử trong transaction. Vì dữ liệu vẫn tăng, trước lần thực thi được phê duyệt phải dừng Backend ingestion, chạy lại preflight read-only và cập nhật cả tổng count lẫn distribution. Nếu điều kiện không khớp, script sẽ dừng; không được bỏ guard để “cho chạy qua”.

Đã chạy SQL Server `SET PARSEONLY ON` trên đúng DB disposable để kiểm tra cú pháp; **PARSEONLY=PASS**, script không được thực thi và không có ghi DB.

## 5. SQL integration tests

Đã chạy trên fixture LocalDB mới, tự sinh tên `SmartFarmLeaseIT_a961a465cd254604bb4aef88642b0889`, server `LAPTOP-UKV16E8V\LOCALDB#EF965CAD`. Không dùng DB E2E mục tiêu, `SmartFarmMiniDb`, WebAPI, MQTT hay phần cứng.

Kết quả từ process thật:

```text
Passed! - Failed: 0, Passed: 2, Skipped: 0, Total: 2, Duration: 2 s
```

- `DeviceOwnershipTransfer_ConcurrentCompareAndSwapPreservesHistoryAndAccessScope`: PASS — hai context cùng thử chuyển, chỉ một compare-and-swap thành công; DeviceCode/DeviceId giữ nguyên, SensorReading hiện hữu còn nguyên, owner cũ không còn thấy thiết bị trong danh sách và owner thắng có thiết bị.
- `DeviceRepository_OnlyConfirmedAndUnlockedAccountsAreEligibleTransferTargets`: PASS — account xác nhận và không lockout được chấp nhận; missing/unconfirmed/locked bị từ chối.

TRX ghi `Passed=2, Failed=0, Skipped=0`, mỗi test có `outcome="Passed"`. Bằng chứng:

- [run.log](D:/GitHub/Smart%20Farm%20mini/Smart-Farm-Mini/.ai/e2e-ownership-sql-qa-20261126/run.log)
- [ownership-sql.trx](D:/GitHub/Smart%20Farm%20mini/Smart-Farm-Mini/.ai/e2e-ownership-sql-qa-20261126/ownership-sql.trx)
- [database-identity.txt](D:/GitHub/Smart%20Farm%20mini/Smart-Farm-Mini/.ai/e2e-ownership-sql-qa-20261126/database-identity.txt)

Controller/API unit tests bổ sung trước đó đạt **59/59**; test cũ nhận 403 và target nhận 200 sau khi OwnerId đổi trong response test.

## 6. Independent QA

QA độc lập xác minh database fixture test là `SmartFarmLeaseIT_a961a465cd254604bb4aef88642b0889`, review TRX 2/2 PASS và xác nhận không truy cập SmartFarmMiniDb/API/MQTT/hardware. QA review script không thực thi. Góp ý về owner email NULL, evidence sau COMMIT, per-type count guard và giới hạn rollback sau COMMIT đã được xử lý. **Final independent QA: PASS cho artifacts chuẩn bị**; script vẫn chưa chạy, target chưa tạo, reassignment vẫn NO-GO.

## 7. Điều kiện và quyền cần có trước khi thực thi

Không có quyền thực thi được cấp trong yêu cầu hiện tại. Cần phê duyệt riêng cho tất cả điều kiện sau:

1. Xác nhận target email và UserId thực tế sau khi tạo bằng registration API.
2. Phê duyệt rõ một lần `UPDATE OwnerId` cho `FARM-ESP32-001` trong đúng `SmartFarmMini_E2E_20261125_9C4A`, từ OwnerId cũ trong báo cáo sang target đã xác minh.
3. Xác nhận maintenance window, Backend E2E/telemetry ingestion đã dừng và preflight mới nhất vẫn khớp database/device/owner.
4. Tạo/xác minh backup mới của DB disposable và phê duyệt phương án rollback sau COMMIT. `ROLLBACK` tự động trong script chỉ xử lý lỗi trước COMMIT; sau COMMIT có thể dùng script riêng [E2E_DEVICE_REASSIGNMENT_REVERSE_DO_NOT_EXECUTE.sql](.ai/E2E_DEVICE_REASSIGNMENT_REVERSE_DO_NOT_EXECUTE.sql), sau khi được QA review, điền target ID/email và chụp preflight mới, hoặc restore backup đã xác minh (có thể làm mất các ghi mới sau backup). Script đảo chiều đã được chuẩn bị nhưng chưa chạy; đây không phải quyền thực thi.
5. Phê duyệt chạy đúng file `E2E_DEVICE_REASSIGNMENT_DO_NOT_EXECUTE.sql` sau khi điền target ID/email và cập nhật reading-count guard từ preflight cuối.

Trước khi có các xác nhận trên, trạng thái là **NO-GO**. Không được chạy script qua `sqlcmd`, SSMS, ứng dụng, hay chỉnh OwnerId thủ công. Sau khi chạy được phê duyệt, hậu kiểm phải xác nhận một device row, target OwnerId/email, cùng DeviceId/DeviceCode và toàn bộ SensorReadings nguyên vẹn; nếu hậu kiểm thất bại sau COMMIT thì dừng Backend và chỉ thực hiện phương án rollback sau commit đã phê duyệt, không tiếp tục MQTT.

## 8. Phạm vi không thực hiện

- Không đăng ký target account trong giai đoạn chuẩn bị.
- Không chạy ownership reassignment SQL.
- Không sửa SmartFarmMiniDb hoặc dữ liệu nghiệp vụ của DB đó.
- Không thay đổi lệnh Pending, không bật dispatch, không khởi động broker/backend phục vụ thao tác này.
- Không publish MQTT, không điều khiển thiết bị, không commit/push/merge.

## 9. Cập nhật chuẩn bị ngày 26/11/2026

### 9.1 Target account readiness

**Tại thời điểm rà soát ban đầu: PASS cho việc xác định quy trình; BLOCKED cho việc tạo tài khoản.** Source review xác nhận `POST /api/Auth/register` tạo tài khoản Local và AuthService đánh dấu `EmailConfirmed=true`; luồng đăng ký không yêu cầu email-confirmation riêng. Chính sách mật khẩu yêu cầu tối thiểu 8 ký tự và ít nhất một chữ số. Tài khoản nhận thiết bị phải tồn tại, đã xác nhận email và không còn lockout (`LockoutEnd` null hoặc không muộn hơn thời điểm kiểm tra). Tài khoản được tạo qua API nhận role `User`, không có Admin bypass. Target account sau đó đã được tạo hợp lệ tại §11.

Tạo tài khoản chưa được cấp phép và không thực hiện. Khi được phê duyệt riêng: đăng ký email/username duy nhất thuộc `example.test`, nhập password trực tiếp qua prompt bảo mật/password manager (không đưa vào command line, history hay report), chỉ giữ `user.id` cần thiết; giữ access/refresh token trong bộ nhớ và không ghi log. Xác minh account qua `/api/Auth/me`. Việc tạo account không tự chuyển thiết bị.

### 9.2 Database identity, owner, telemetry và quiescence

**BLOCKED tại lượt chuẩn bị trước (đã được giải quyết qua host execution trong §10).** `whoami` khi chạy sandbox trả `laptop-ukv16e8v\lenovo`, nhưng sandbox không truy cập được per-user LocalDB registry/profile; `sqllocaldb info` thất bại và `sqlcmd` timeout. Tại lượt đó chưa xác minh được server/database/device/readings mới. §10 có preflight mới, nhưng vẫn không thay thế preflight cuối sau khi ingestion được dừng.

Ở kiểm tra runtime cục bộ không thấy listener tại port 5205/5206; truy vấn process bằng CIM bị từ chối quyền. Đây chỉ là quan sát sandbox tại thời điểm kiểm tra, không chứng minh mọi nguồn ingestion đã dừng. Không xác nhận được telemetry đang chạy hay không, và không có hai snapshot SQL mới để chứng minh quiescence. Phân loại blocker hiện tại là **giới hạn truy cập LocalDB/Windows host execution trong Codex**, chưa đủ dữ liệu để kết luận SQL Server instance/database bị lỗi hoặc Windows account không đúng.

Trước thao tác được phê duyệt, trên Windows host có quyền LocalDB cần chạy lại SELECT identity/Device/owner/count. Dừng Backend E2E ingestion trước đó, rồi chụp hai snapshot cách nhau ít nhất 30 giây (tổng và count từng SensorType, kèm `MAX(ReceivedAtUtc)`) và yêu cầu cả count lẫn timestamp không đổi. Nếu còn thay đổi, dừng và tìm đúng ingestion process; không bỏ guard trong script.

### 9.3 Backup/restore readiness

**BLOCKED cho backup/restore thực tế; PASS cho quy trình dự kiến.** Không tạo backup ở lượt này do không thể kết nối LocalDB; không có backup mới hoặc bằng chứng restore mới. Khi LocalDB khả dụng và maintenance được phê duyệt: xác minh lại DB identity và file paths; tạo backup file mới, không ghi đè file cũ, dùng `BACKUP DATABASE ... WITH COPY_ONLY, CHECKSUM`; chạy `RESTORE VERIFYONLY ... WITH CHECKSUM`; lấy logical file names bằng `RESTORE FILELISTONLY`; restore sang tên clone duy nhất với MDF/LDF paths riêng bằng `WITH MOVE`, không ghi đè DB tồn tại. Chỉ sau đó chạy `DBCC CHECKDB`/read-only identity + row-count checks trên clone. Nếu backup/restore path/name va chạm hoặc database đích đã tồn tại, dừng.

Khung lệnh cần hoàn thiện bằng đường dẫn và logical file names vừa truy vấn (không chạy ở lượt chuẩn bị):

```sql
BACKUP DATABASE [SmartFarmMini_E2E_20261125_9C4A]
TO DISK = N'<new unique .bak path>' WITH COPY_ONLY, CHECKSUM, INIT, STATS = 5;
RESTORE VERIFYONLY FROM DISK = N'<new unique .bak path>' WITH CHECKSUM;
RESTORE FILELISTONLY FROM DISK = N'<new unique .bak path>';
-- Then RESTORE ... WITH MOVE to a never-before-used rehearsal DB name and unique MDF/LDF paths.
```

`INIT` is acceptable only for a newly selected unique backup file whose non-existence has been checked. Never use it on an existing backup. Rollback preference after a committed reassignment is the separately guarded reverse script below; restore the backup only if reverse reassignment is unsafe, because restore may discard later telemetry writes.

### 9.4 Forward/reverse script review

Forward script remains in [E2E_DEVICE_REASSIGNMENT_DO_NOT_EXECUTE.sql](.ai/E2E_DEVICE_REASSIGNMENT_DO_NOT_EXECUTE.sql), still fail-closed with target ID/email `NULL`. Review confirmed exact DB/device/old owner checks, eligibility check, SERIALIZABLE and row locks, conditional one-row UPDATE, total/per-type count guards, and two-way full-row SensorReadings comparison. Added explicit NULL checks for selected device/owner/active/deleted fields. Reading count values in that script (1,860 total and 620 each for SensorType 2/3/5) are stale historical observations and must be refreshed only by read-only preflight after ingestion quiesces.

Prepared [E2E_DEVICE_REASSIGNMENT_REVERSE_DO_NOT_EXECUTE.sql](.ai/E2E_DEVICE_REASSIGNMENT_REVERSE_DO_NOT_EXECUTE.sql) as a separate guarded post-COMMIT recovery operation. It is also unexecuted and fails closed until verified target owner ID/email and fresh reading count are filled. It checks exact database, device identity, current owner equals the verified post-transfer account, restore owner matches the known original identity and is confirmed/unlocked, device remains active/not deleted, uses SERIALIZABLE locking and conditional one-row UPDATE, compares the complete SensorReadings snapshot both ways, and returns BEFORE/AFTER evidence only after commit. If any owner/device/count check fails, it rolls back. Whether this reverse is appropriate must be decided at the later execution approval; otherwise use the verified backup restore plan.

No test on the target database was run. SQL syntax parsing against LocalDB was also blocked this turn; no script was executed against any database.

### 9.5 Independent QA and test evidence

Existing test evidence remains `SmartFarmLeaseIT_a961a465cd254604bb4aef88642b0889`, a separate uniquely named LocalDB fixture: **2/2 tests passed** for concurrent compare-and-swap/history/access-scope behavior and confirmed/unlocked target eligibility. TRX and process output are in `.ai/e2e-ownership-sql-qa-20261126/`.

Independent QA reviewed the prepared SQL artifacts. Một fresh independent rerun của test fixture từng bị **BLOCKED** trước testhost do LocalDB/registry isolation và `dotnet test` restore/build failure; vì vậy 2/2 là bằng chứng fixture có sẵn, không phải một test rerun mới của lượt này. Riêng read-only DB preflight và GET readiness ở §10 đã được QA độc lập xác nhận. QA không thực thi reassignment.

### 9.6 Authorization needed / current disposition

**NO-GO.** Target account đã được tạo và xác minh tại §11; tuy nhiên chưa chứng minh telemetry quiescence, chưa tạo/xác minh backup và restore clone. DB preflight identity/device/owner hiện đã được xác minh tại §10; test rerun độc lập mới vẫn chưa có. Forward/reverse SQL chỉ là artifact chuẩn bị.

Before executing anything, require a separate explicit one-time approval that identifies: (1) exact target database `SmartFarmMini_E2E_20261125_9C4A`; (2) `FARM-ESP32-001`, current expected owner and verified target `UserId`/email; (3) the exact forward script revision/hash and expected reading snapshot; (4) maintenance window confirming ingestion is stopped; (5) fresh backup path plus successful `RESTORE VERIFYONLY` and disposable-clone restore; and (6) selected post-COMMIT recovery method. A later user message must explicitly command execution; prior request only authorizes preparation. Never execute the production database script or touch `SmartFarmMiniDb`.

## 10. Read-only LocalDB preflight update ngày 26/11/2026

### 10.1 Windows / LocalDB root cause

**PASS — blocker truy cập đã gỡ qua Windows host execution được cấp quyền.** `whoami` là `laptop-ukv16e8v\lenovo`; LocalDB ghi owner `LAPTOP-UKV16E8V\Lenovo`, cùng tài khoản (không phân biệt hoa/thường). Lệnh trong sandbox thường bị cô lập khỏi per-user LocalDB registry/profile: `sqllocaldb info` không đọc được cấu hình registry và `sqlcmd` timeout. Khi dùng Windows host execution nâng quyền, `sqllocaldb info MSSQLLocalDB` trả instance `MSSQLLocalDB`, version `17.0.4025.3`, state `Running`, pipe `LOCALDB#EF965CAD`; `sqlcmd -E` kết nối thành công. Đây là giới hạn quyền/context của sandbox, không phải bằng chứng SQL instance hay DB hỏng và cũng không phải sai Windows identity.

### 10.2 Database identity và ownership — SELECT-only

**PASS.** Truy vấn `SELECT` trả:

| Kiểm tra | Kết quả hiện tại |
|---|---|
| SQL Server | `LAPTOP-UKV16E8V\LOCALDB#EF965CAD` |
| Database | `SmartFarmMini_E2E_20261125_9C4A` |
| Trạng thái | `ONLINE` |
| DeviceCode | `FARM-ESP32-001`, đúng một hàng |
| DeviceId | `6816241C-4666-4B2B-B2DE-DA23796B4CC1` |
| OwnerId | `05A9A1F0-0133-43B7-837E-FB8CA0F6B82D` |
| Owner email | `esp32-e2e-d8a1911bc57b464f811057731c600505@example.test` |
| IsActive / IsDeleted | `1 / 0` |
| LastSeenAtUtc | `2026-11-26 04:43:23.3298086 +00:00` |

Danh tính device/owner khớp preflight lịch sử. Chỉ truy cập DB E2E được chỉ định; không truy cập `SmartFarmMiniDb`.

### 10.3 SensorReadings snapshot và quiescence

**PASS — ba snapshot quan sát ổn định; NOT VERIFIED — quiescence dài hạn.** Snapshot lúc `2026-11-26 06:39:29.8737706Z`: tổng **2.166**, SensorType `2=722`, `3=722`, `5=722`; `ReceivedAtUtc` mới nhất `04:43:23.3312877Z`. QA độc lập lấy snapshot khoảng `06:40:06Z`: cùng tổng/phân bố. Lượt kiểm tra cuối lúc `06:42:38.0883569Z` một lần nữa trả tổng **2.166**, cùng phân bố và cùng `LastReceivedAtUtc`. Không có reading mới được lưu trong khoảng quan sát gần 3 phút; timestamp cuối vẫn cũ hơn khoảng 1 giờ 59 phút.

Hai snapshot ngắn không đảm bảo hệ thống đã được quiesce: không dừng ingestion theo yêu cầu và backend vẫn đang operational, nên message có thể tiếp tục đến sau. Cần dừng Backend E2E riêng trong maintenance window được duyệt, rồi lặp lại preflight/count check trước khi sửa ownership.

### 10.4 Backend và ingestion status

**PASS — backend operational/readiness; NOT VERIFIED — có message telemetry mới đang được xử lý.** Listener `127.0.0.1:5206` thuộc `dotnet` chạy `SmartFarm.WebAPI.dll`. GET `/health/ready` trả `Ready`, database đúng DB E2E, MQTT broker `Connected` qua TLS 8883, telemetry filter `smartfarm/device/FARM-ESP32-001/telemetry`, subscription `GrantedQoS1`, thiết bị `registeredAndActive=true`, `telemetryReady=true`, `CommandDispatchEnabled=false`, ACK subscription disabled. Đây là bằng chứng kết nối/subscription sẵn sàng, không phải bằng chứng có telemetry mới đang được nhận: DB không có reading mới sau 04:43:23Z trong snapshot hiện tại.

Không dừng process/backend. Dữ liệu readiness không bao gồm credential. Không publish MQTT hay gọi endpoint thay đổi dữ liệu.

### 10.5 Independent QA

**PASS — đối chiếu độc lập read-only.** QA Agent độc lập xác nhận LocalDB identity/state, server/database identity, duy nhất một device row, owner/email/active state, readings `2.166` và `722` mỗi loại, snapshot thứ hai ổn định, cùng GET readiness. QA không đăng ký account, không chạy script và không ghi database. Các lần thất bại trước đó trong sandbox thường được giải thích bởi Windows registry/profile isolation; elevated host execution đã gỡ blocker truy cập trong lượt này.

QA cũng rà lại hai script hiện tại: forward script có NULL guards tường minh; reverse script yêu cầu owner mới đã xác minh, owner cũ đúng email và confirmed/unlocked, khóa giao dịch, UPDATE có điều kiện đúng một hàng, kiểm tra full SensorReadings snapshot và chỉ xuất evidence sau COMMIT. Static review PASS; không thực thi SQL.

### 10.6 Kết luận cập nhật

- **LocalDB access blocker: PASS / RESOLVED** qua Windows host execution được cấp quyền.
- **Identity, database ONLINE, device owner và readings snapshot: PASS** tại thời điểm preflight nêu trên.
- **Backend readiness / MQTT subscription: PASS; command dispatch vẫn DISABLED.**
- **Telemetry quiescence: BLOCKED cho maintenance** vì Backend vẫn operational; hai snapshot chỉ chứng minh không có reading mới trong khoảng ~37 giây quan sát.
- **Backup/restore readiness trong task này: NOT RUN theo giới hạn yêu cầu.**
- **Target account: PASS — created and verified via API, see §11.**
- **Ownership reassignment và reverse script: NOT EXECUTED.**
- **An toàn chuẩn bị maintenance:** DB identity hiện đã được xác minh, nhưng chưa đủ điều kiện để reassignment. Cần phê duyệt riêng target account đã xác minh, cửa sổ bảo trì, dừng ingestion bởi người vận hành, snapshot cuối, backup/restore verification ở phase được duyệt và lệnh thực thi riêng.

## 11. Tạo target E2E account — 26/11/2026

### 11.1 Isolation preconditions

**PASS.** Trước khi gọi API, Windows host execution xác nhận `/health/ready` trả `Ready`, `databaseName=SmartFarmMini_E2E_20261125_9C4A`, `CommandDispatchEnabled=false`, MQTT telemetry subscription `GrantedQoS1`. SELECT-only preflight xác nhận SQL Server `LAPTOP-UKV16E8V\LOCALDB#EF965CAD`, đúng database E2E và trạng thái `ONLINE`. Không dùng cấu hình Development mặc định; không truy cập `SmartFarmMiniDb`.

### 11.2 Target account identity and authentication

**PASS.** Đăng ký đúng một tài khoản qua `POST /api/Auth/register`, sau đó xác minh access session bằng `GET /api/Auth/me`. Chỉ các định danh tài khoản được ghi dưới đây:

| Field | Value |
|---|---|
| UserId | `c9d5a119-4313-4664-84f6-d768e37885c4` |
| Username | `farm-e2e-target-b67cf1dc9637` |
| Email | `farm-e2e-target-b67cf1dc9637@example.test` |

Password được sinh ngẫu nhiên, lưu dưới dạng DPAPI CurrentUser-protected trong secret store cục bộ ngoài repository; password/token không được in ra hoặc ghi vào báo cáo. Database SELECT xác nhận đúng user row, `EmailConfirmed=true`, `LockoutEnd=NULL` (không bị khóa). Public registration cấp role `User` theo implementation hiện tại.

### 11.3 Device and historical readings after registration

**PASS.** Sau đăng ký, SELECT-only truy vấn xác nhận `FARM-ESP32-001` vẫn xuất hiện đúng một lần với DeviceId `6816241C-4666-4B2B-B2DE-DA23796B4CC1`, owner cũ `05A9A1F0-0133-43B7-837E-FB8CA0F6B82D` / `esp32-e2e-d8a1911bc57b464f811057731c600505@example.test`, `IsActive=1`, `IsDeleted=0`. Không gọi ownership transfer API và không chạy reassignment SQL.

**PASS (orchestrator); NOT VERIFIED independently row-by-row.** Trước/sau registration, snapshot in-memory của toàn bộ 2.166 SensorReadings được so sánh theo Id và toàn bộ cột (DeviceId, SensorType, MessageId, Value, Unit, RecordedAtUtc, ReceivedAtUtc). Không có hàng lịch sử nào bị thiếu hoặc thay đổi; không phát sinh reading mới trong khoảng thực hiện. DeviceCode, DeviceId và OwnerId không đổi. QA độc lập xác nhận lại số lượng/phân bố và timestamp đầu/cuối không đổi, đồng thời kiểm tra một số hàng hiện tại; QA không có baseline từng hàng được lưu độc lập từ trước đăng ký để so sánh toàn bộ nội dung.

### 11.4 Independent QA

**PASS** cho database isolation, account persistence/eligibility, device owner/active state và counts/timestamps. QA độc lập xác nhận health trỏ đúng DB E2E, dispatch=false, target user tồn tại với đúng UserId/username/email, `EmailConfirmed=1`, `LockoutEnd=NULL`, `LockoutEnabled=1`, `AccessFailedCount=0`; thiết bị còn thuộc owner cũ và readings là 2.166 (722 mỗi loại 2/3/5). **NOT VERIFIED** độc lập cho phép so sánh đầy đủ từng hàng lịch sử trước/sau vì QA không giữ baseline row-level trước registration; phép đối chiếu đầy đủ do orchestrator thực hiện trong lúc đăng ký. QA chỉ chạy GET/SELECT, không gọi register/login, không đọc secret file, không thực thi script và không sửa DB.

### 11.5 Remaining steps before ownership reassignment

Target account creation không cấp quyền chuyển thiết bị. Trước reassignment vẫn cần: (1) QA độc lập xác nhận; (2) phê duyệt riêng target UserId nêu trên và một lần đổi OwnerId của đúng DeviceCode trong đúng DB E2E; (3) maintenance window và người vận hành dừng E2E Backend/telemetry, không tự dừng trong task này; (4) final SELECT-only preflight xác nhận DB/device/old owner và counts ổn định; (5) backup mới, `RESTORE VERIFYONLY`, restore clone trong phase được phép; (6) dùng clone-specific scripts và làm mới count guards từ clone đã restore; original source scripts tiếp tục fail-closed; và (7) lệnh thực thi riêng. Cho đến khi đủ các bước này, reassignment tiếp tục **NO-GO**.

## 12. Backup and clone rehearsal preparation — 26/11/2026

### 12.1 Fresh source preflight (SELECT-only)

**PASS.** Trên Windows host với `whoami=laptop-ukv16e8v\lenovo`, LocalDB `MSSQLLocalDB` đang chạy dưới cùng owner `LAPTOP-UKV16E8V\Lenovo`; instance/server `LAPTOP-UKV16E8V\LOCALDB#EF965CAD`. Query xác nhận đúng database `SmartFarmMini_E2E_20261125_9C4A`, state `ONLINE`.

`FARM-ESP32-001` tồn tại đúng một lần: DeviceId `6816241C-4666-4B2B-B2DE-DA23796B4CC1`, OwnerId vẫn là `05A9A1F0-0133-43B7-837E-FB8CA0F6B82D`, old-owner email đúng, `IsActive=1`, `IsDeleted=0`. Target account `c9d5a119-4313-4664-84f6-d768e37885c4` / `farm-e2e-target-b67cf1dc9637@example.test` tồn tại, `EmailConfirmed=1`, `LockoutEnabled=1`, `LockoutEnd=NULL`, `AccessFailedCount=1`; điều kiện eligibility của service vẫn đạt vì account hiện không bị khóa.

Snapshot mới nhất tại `2026-11-26 07:32:27.4536050Z`: SensorReadings tổng **2.166**; SensorType `2=722`, `3=722`, `5=722`. Dải thời gian lưu là `02:43:06Z`–`04:43:23Z`. Snapshot độc lập khoảng `07:31:31Z` có cùng tổng/phân bố/timestamp. Không có dữ liệu mới trong khoảng quan sát, nhưng đây không phải chứng cứ đủ để xem ingestion đã được dừng.

### 12.2 Backend/telemetry safety

**PASS** cho cấu hình an toàn hiện thời: `/health/ready` trả `Ready` và đúng database E2E; backend listener `127.0.0.1:5206` vẫn hoạt động; MQTT Cloud `Connected`, telemetry subscription `GrantedQoS1`, `telemetryReady=true`, `CommandDispatchEnabled=false`. **NOT VERIFIED** rằng không có telemetry packet mới đang đến: readings gần nhất đã cũ, nhưng pipeline còn hoạt động và chưa được dừng. Không dừng backend, không gửi MQTT command, không truy cập `SmartFarmMiniDb`, không chạm firmware/actuator.

### 12.3 Backup path, permissions and capacity

**PASS** cho kiểm tra sơ bộ collision/space/ACL; **NOT VERIFIED** cho việc tạo backup thật. Candidate path duy nhất đã kiểm tra không tồn tại:

```text
C:\Users\Lenovo\AppData\Local\SmartFarmMini\Backups\SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c.bak
```

Candidate clone name `SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c` chưa tồn tại (`DB_ID=NULL`); candidate MDF/LDF paths dưới `...\SmartFarmMini\Rehearsal\` cũng không tồn tại. Existing root `C:\Users\Lenovo\AppData\Local\SmartFarmMini` có ACL `FullControl` cho `LAPTOP-UKV16E8V\Lenovo`; LocalDB instance chạy dưới đúng user đó. Backup/Rehearsal subfolders chưa tồn tại nên sẽ chỉ được tạo sau khi cấp quyền. Không có file write-probe nào được tạo; quyền ghi thực tế của SQL BACKUP/RESTORE sẽ chỉ được chứng minh bằng lần thực hiện đã phê duyệt.

C: còn khoảng **18.75 GiB**. Source database hiện cấp phát MDF 8 MiB + LDF 8 MiB, nên dung lượng hiện tại dư đáng kể cho một backup và clone; phải kiểm tra lại free space/path collision ngay trước lúc backup vì trạng thái có thể đổi.

Chuỗi lệnh dự kiến (chưa chạy; thay logical names bằng giá trị mới đọc từ `RESTORE FILELISTONLY`):

```sql
BACKUP DATABASE [SmartFarmMini_E2E_20261125_9C4A]
TO DISK = N'C:\Users\Lenovo\AppData\Local\SmartFarmMini\Backups\SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c.bak'
WITH COPY_ONLY, CHECKSUM, INIT, STATS = 5;
RESTORE VERIFYONLY FROM DISK = N'<same unique backup path>' WITH CHECKSUM;
RESTORE FILELISTONLY FROM DISK = N'<same unique backup path>';
RESTORE DATABASE [SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c]
FROM DISK = N'<same unique backup path>'
WITH MOVE N'<logical data name from FILELISTONLY>' TO N'C:\Users\Lenovo\AppData\Local\SmartFarmMini\Rehearsal\SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c.mdf',
     MOVE N'<logical log name from FILELISTONLY>' TO N'C:\Users\Lenovo\AppData\Local\SmartFarmMini\Rehearsal\SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c_log.ldf',
     CHECKSUM, RECOVERY, STATS = 5;
```

`INIT` chỉ chấp nhận sau khi cùng unique `.bak` path được kiểm tra vắng mặt ngay trước lệnh. Không dùng `REPLACE`; kiểm tra lại `DB_ID()` và MDF/LDF path collision trước restore. Backup, `VERIFYONLY`, `FILELISTONLY` và restore đều **chưa thực hiện** theo giới hạn task này.

### 12.4 Clone-only rehearsal scripts and parameter binding

Hai rehearsal copies được chuẩn bị riêng:

- [Forward clone script](.ai/E2E_DEVICE_REASSIGNMENT_CLONE_FORWARD_DO_NOT_EXECUTE.sql)
- [Reverse clone script](.ai/E2E_DEVICE_REASSIGNMENT_CLONE_REVERSE_DO_NOT_EXECUTE.sql)

Chúng guard `DB_NAME()` chính xác bằng candidate clone `SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c`, dùng DeviceCode/DeviceId đã xác minh, target OwnerId/email đã đăng ký, old OwnerId/email, reading guard **2.166 / 722 mỗi loại 2, 3, 5**. Forward source script và reverse source script không bị thay đổi trong bước tạo clone copies; source scripts vẫn giữ guard database gốc, target/current-owner chưa điền fail-closed.

QA phát hiện comment clone scripts ban đầu chưa phù hợp với các giá trị đã điền. Đã sửa comment và thêm `@RehearsalExecutionApproved=0` default-off guard vào cả hai clone copies; chúng sẽ THROW trước transaction nếu chưa được bật rõ ràng sau phê duyệt. Trước khi rehearsal, phải kiểm tra clone sau restore, cập nhật mọi count guard từ dữ liệu clone thực tế (không mặc định 2.166 nếu backup khác snapshot), rồi mới xin/chờ lệnh riêng. Scripts không được chạy trên source E2E database.

Kế hoạch rehearsal sau khi được duyệt: restore clone; xác minh clone DB identity, schema, user/device/reading counts; tách clone khỏi Backend/MQTT/hardware; chạy forward clone script và hậu kiểm owner/history; chạy reverse clone script và hậu kiểm owner cũ/history; QA độc lập xác nhận không đổi source. **Không bước nào trong chuỗi này đã được chạy.**

### 12.5 Independent QA and remaining approvals

**Independent QA PASS** cho read-only source identity/device/target eligibility/counts, backend health/dispatch-disabled state, candidate clone/path collision và static review các transaction guards. QA xác nhận backend còn operational, nên không thể tuyên bố ingestion đã quiesce. QA review cuối xác nhận hai clone scripts guard đúng clone, default-off bit ngăn thực thi trước phê duyệt, tham số/counts phù hợp và comment đã sửa. Không có script/database execution trong QA.

**Trạng thái tổng thể: BACKUP/RESTORE/REHEARSAL BLOCKED — cần phê duyệt riêng.** Trước khi tiến hành, yêu cầu quyền rõ ràng cho: (1) tạo backup COPY_ONLY/CHECKSUM tại exact path trên; (2) RESTORE VERIFYONLY/FILELISTONLY và restore sang đúng clone DB/MDF/LDF candidates không ghi đè; (3) chạy forward/reverse chỉ trên clone sau preflight và bật default-off guard. Trước mỗi bước phải kiểm tra lại path/database collisions, free space, exact DB identity, reading counts, cùng backup checksum. Không cần và không được cấp quyền reassignment trên source E2E database.
