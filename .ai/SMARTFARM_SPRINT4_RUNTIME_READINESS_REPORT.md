# Smart Farm Mini — Sprint 4B Runtime Readiness

**Ngày:** 05/12/2026 (Asia/Saigon)
**Nhánh:** `feature/sensor-analytics-alerts
**HEAD:** `4e6dc7c756c0a7387a5304eb41c8870b47bee5be
**Database live:** `(localdb)\MSSQLLocalDB` / `SmartFarmMiniDb
**Scope:** read-only preflight trên DB live; backup, migration rehearsal và worker runtime chỉ trên bản sao disposable. Không push/merge.

## Kết luận nhanh

- Backend build và full suite cùng toàn bộ SQL opt-in fixtures: **250/250 PASS**, 20 test SQL trong tổng số thực tế; 0 skipped/failed.
- Frontend: **115/115 PASS**; typecheck và production build PASS.
- Database live preflight: **PASS, SELECT-only**. Có 7 migration history records; migration 8 là pending duy nhất; 0 alert và 0 duplicate unresolved groups lúc preflight.
- Backup/restore và migration 8 rehearsal trên clone: **PASS**. Clone có 8 migration history records, schema migration 8 đúng, dữ liệu nghiệp vụ không đổi.
- Isolated hosted worker runtime: **PASS trên clone**, MQTT disabled; 90/90 batch, 63 aggregate buckets khớp truy vấn raw SQL. Alert rows sinh ra trên clone là kết quả dữ liệu snapshot, không phải sự cố phần cứng.
- Browser MCP: **BLOCKED** vì Chrome bridge báo `browser-client is not trusted`; không vượt trust boundary.
- Live migration và bật writers chưa thực hiện. Cần một phê duyệt riêng của operator cho 5 thao tác được liệt kê ở cuối báo cáo.

## 1. Git và source identity

- Branch/HEAD đúng baseline Sprint 4; working tree có các thay đổi Sprint 4 chưa commit.
- Bản clean source dùng để Backend regression có 225 file backend/config/test, manifest SHA-256 `E037B84D784CB70113BFD9B337116D102D9A1CA2D61D88791FBBC731AB3139EE`, khớp workspace tại thời điểm build/test.
- Không có thay đổi trên remote, không commit/push/merge trong bước xác minh này.
- `.tmp-sprint4b-*` là các bản sao build/test nội bộ bị ignore; không đưa vào Git. Backup/clone SQL được giữ lại, không tự xóa.

## 2. Independent Backend regression

### Kết quả

- WebAPI và UnitTests clean build: **PASS**, 0 warning/error.
- Full Backend + SQL opt-in: **250 passed / 0 failed / 0 skipped**, gồm 20 test SQL integration thực tế được discovery; số lượng cao hơn 18 dự kiến do test inventory hiện tại.
- TRX: `.tmp-sprint4b-strictfilter-63b1195b7ff24371ac634fe7ca323007/backend/SmartFarm.UnitTests/TestResults/SmartFarmSprint4B-strictfilter.trx`.
- TRX được QA agent đọc độc lập: 250/250; trong đó có `ModelSnapshot_HasNoPendingChanges`, `GetAggregatesAsync_WaterLevelDoesNotExposeAverage`, và schema-guard SQL integration.

### VSTest root cause

Trong sandbox, `testhost.exe` không mở được TCP loopback tới VSTest console (`SocketException 10013`), dẫn tới testhost timeout trước khi test discovery. Chạy bằng Windows host execution được cấp quyền đã khắc phục; đây là giới hạn socket của môi trường hạn chế, không phải lỗi test code.

Opt-in SQL fixtures được kiểm tra trước: mỗi class tạo database LocalDB mới, tên `SmartFarmLeaseIT_{GUID}`, từ chối collision, chỉ dùng Integrated Security, áp migrations, và giữ database lại để kiểm tra. Không fixture nào dùng `SmartFarmMiniDb`; không có broker hoặc thiết bị vật lý.

## 3. Read-only preflight trên SmartFarmMiniDb

- SQL Server identity: `LAPTOP-UKV16E8V\LOCALDB#29367C74`; database `SmartFarmMiniDb`, trạng thái ONLINE. MDF/LDF đã được xác nhận ở thư mục LocalDB của user; không thay đổi file database.
- Có đúng 7 history entries, tới `20261125012849_AddDeviceCommandDispatchLeases`. Migration duy nhất đang pending là `20261204120000_AddTelemetryAlertResolutionAndActiveIndex`.
- `Alerts`: 0 rows, 0 unresolved, 0 duplicate groups theo `(DeviceId, AlertCode)`.
- `SensorReadingAggregates`: table tồn tại, 0 rows lúc preflight.
- `DeviceCommands`: 5 Pending lịch sử, cả 5 đã hết hạn, dispatch attempts = 0, leases = 0. Không truy vấn/hiển thị payload.
- Snapshot readings thay đổi theo thời gian vì telemetry tiếp tục đến trong khi kiểm tra:
  - Preflight sớm: 13.912 rows.
  - Tại thời điểm backup: 13.957 rows — SoilMoisture 327, AirTemperature 4.543, AirHumidity 4.543, WaterLevel 4.544.
  - SELECT sau đó: 14.176 rows — SoilMoisture 327, AirTemperature 4.616, AirHumidity 4.616, WaterLevel 4.617; không có NULL/enum khác/WaterTemperature.
- Như vậy chênh lệch 45 rồi 219 rows là telemetry mới tự nhiên giữa các snapshot, không phải migration hay rehearsal sửa DB live. Sensor history trong snapshot trải từ 19/11 đến 04/12/2026; sensor types 2/3/5 mới nhất ghi nhận `2026-12-04 17:05:39Z`.
- Không chạy bất kỳ migration-history adoption, `database update`, seed hoặc DML trên live DB.

## 4. Backup và migration 8 rehearsal

### Backup

- COPY_ONLY + CHECKSUM: **PASS**.
- Backup: `C:\Users\Lenovo\SmartFarmMini_S4B_20261204_0de6c80a749a4c0c9b19804641712212.bak` (11.063.296 bytes).
- SHA-256: `B11285E3ED2A299EC729748A571C631757DFCD7A66E484E5DF5618F14663377B`.
- `RESTORE VERIFYONLY WITH CHECKSUM` và `FILELISTONLY`: **PASS**.
- Restore vào database/files mới: `SmartFarmMini_S4B_20261204_0de6c80a749a4c0c9b19804641712212`; collision/path guards đạt. Backup và các clone được giữ lại.

### Migration script và nội dung

- Script chuyển từ migration 7 sang 8 được tạo/review; SHA-256 `E9C9ECA04DF9FE954FDE38B8E19346EF521518A37FA417D70901B9C3138E7256`.
- Chỉ có các thao tác đã kỳ vọng: thêm `Alerts.ResolutionType tinyint NULL`, thêm `Alerts.ConditionRecoveredAtUtc datetimeoffset NULL`, kiểm tra duplicate unresolved để `THROW 51000` nếu có, tạo unique filtered index `UX_Alerts_Active_DeviceId_AlertCode` trên `(DeviceId, AlertCode)` với predicate `[IsResolved] = 0`, và thêm migration history record. Không có DELETE/UPDATE dữ liệu nghiệp vụ, drop table hay replay migration cũ.
- EF migration list trên clone xác nhận migration 8 pending trước và applied sau; clone có 8 history records, không còn migration pending.
- Sau migration, clone giữ nguyên: 3 users, 3 devices, 13.957 SensorReadings, 5 DeviceCommands, 44 RefreshTokens, 0 Alerts, 0 Aggregates. Hai cột mới nullable và index/filter đúng.
- Model compatibility: unit test `ModelSnapshot_HasNoPendingChanges` **PASS** trong TRX. Lệnh CLI `dotnet ef migrations has-pending-model-changes` không được auto-review cho chạy vì thiếu tùy chọn pin connection; không retry bằng đường vòng.

### Duplicate guard

- Fixture restore thứ hai: chèn 2 alert duplicate unresolved tổng hợp chỉ vào fixture; áp migration 8 nhận lỗi guard `THROW 51000` như mong đợi.
- Transaction rollback giữ nguyên cả 2 fixture rows, migration history còn 7, hai cột/index migration 8 không tồn tại. Không xóa/resolve dữ liệu thử.
- Live DB duplicate groups vẫn là 0 tại preflight.

## 5. Worker activation và isolated runtime

### Fail-closed configuration

- Cả `AlertEngine:Enabled` và `SensorAggregation:Enabled` mặc định false; `RuntimeWorkers:EnableInDevelopment` cũng false.
- Development chỉ cho phép bật riêng một worker khi cờ global true **và** cờ worker tương ứng true. Thiếu/sai boolean giữ worker off. Hai worker bật độc lập.
- Command creation, MQTT command dispatch và ACK subscription không bị worker opt-in thay đổi; môi trường Development giữ creation=false, dispatch=false, ACK filter rỗng.
- Worker không có MQTT publisher/command dependency.
- Trước khi resolve repository, schema guard read-only xác nhận migration history, required table/columns, unique key của aggregation và filtered index của Alerts. Predicate index được chuẩn hóa và phải bằng chính xác `IsResolved=0`; thiếu index hoặc index sai predicate làm worker `BlockedBySchema`. Schema-check exception làm worker `SchemaCheckFailed` và không resolve repository.
- `/health/ready` trả worker config flags và runtime states đã sanitize; không trả secret hoặc SQL detail.
- SQL integration case chứng minh migration history đầy đủ nhưng index vật lý bị thiếu hoặc filter sai vẫn chặn worker.

### Hosted worker chạy trên clone

- WebAPI chạy riêng trên cổng 5207, target đúng clone rehearsal, `Mqtt.Enabled=false`, command creation/dispatch=false, ACK subscription off; hai worker opt-in chỉ trong tiến trình thử nghiệm.
- `/health/ready`: database đúng clone, `Ready`; hai worker `Enabled`; MQTT `Disabled`; command flags false; ACK disabled.
- Aggregation hoàn thành **90/90 batch** 24 giờ trên cửa sổ backfill 90 ngày. Tạo 63 bucket từ 13.957 raw readings; truy vấn SQL độc lập so sánh đủ 63 bucket: 0 bucket thiếu, 0 orphan, 0 Min/Max/Average/Count mismatch. Ví dụ AirHumidity bucket `2026-12-04 15:00Z`: Count 360, Min 28.60, Max 28.70, Avg 28.61, khớp raw rows.
- Có 20 WaterLevel buckets; API contract test xác nhận `avgValue=null`, UI không trình bày water state như phần trăm.
- Alert worker tạo 4 rows trên clone theo trạng thái lịch sử trong snapshot: 1 `DEVICE_OFFLINE` Critical, 1 mỗi `STALE_AIR_TEMPERATURE`, `STALE_AIR_HUMIDITY`, `STALE_WATER_LEVEL` Warning. Đây là **fixture-derived alerts**, không khẳng định sự cố thật.
- Restart worker lần thứ hai chạy lại 90/90 batch; số lượng và fingerprint aggregate/alerts/commands giữ nguyên. Năm command lịch sử vẫn không đổi. Các tiến trình thử nghiệm do agent tạo đã được dừng; không dừng WebAPI Development đang chạy.

## 6. Browser MCP và frontend

- Frontend automated suite: **115/115 PASS**, 22 files. `npm run build` (bao gồm typecheck): **PASS**; còn cảnh báo chunk 3D >500 kB và jsdom canvas warning trong tests, không làm fail.
- Browser MCP: **BLOCKED**. Chrome control setup trả `privileged native pipe bridge is not available; browser-client is not trusted`. Không điều khiển Chrome bằng cách khác và không bypass trust/OS policy.
- Để tiếp tục Browser acceptance: mở Chrome, mở Browser MCP extension và hoàn tất bước trust/Allow cho Codex nếu extension hiện lời nhắc; nếu không có lời nhắc, reconnect/authorize extension trong cài đặt Browser MCP. Sau khi bridge trusted, chạy Sensors/Alerts smoke test; không gửi credentials hoặc token vào chat.

## 7. Independent QA

- QA source review độc lập: **không có P0/P1**. Đã phát hiện P2 filter predicate có thể chấp nhận index sai; đã sửa thành exact normalized `IsResolved=0` và thêm SQL negative fixture. QA review lại xác nhận vấn đề đã đóng.
- QA agent đọc TRX current-source và xác nhận counters 250/250, các test model snapshot, WaterLevel API average-null và physical schema guard đều Passed. Backend regression agent là bên thực thi suite trên Windows host; QA agent không tự chạy lại suite.
- Không có independent browser/runtime run trên Chrome. Isolated runtime evidence do Backend regression agent thu thập trên clone; source QA review không truy cập live DB/MQTT/hardware.

## 8. Live activation sizing và rollback

### Expected writes nếu sau này được phê duyệ

1. Migration 8: một history row, hai cột nullable và một unique filtered index; không backfill/UPDATE bảng nghiệp vụ.
2. Aggregation backfill: tối đa 90 batch × 24h; clone tạo 63 bucket từ snapshot 13.957 readings. Live snapshot sau đó đã tăng lên 14.176 rows nên số bucket live có thể nhỉnh hơn; chỉ tạo bucket có raw sample, không tạo giờ rỗng.
3. Alert engine: chỉ tạo records khi condition được xác nhận bởi trạng thái live. Clone tạo 4 alert rows từ trạng thái snapshot; con số đó không phải dự báo hay xác nhận incident trên farm thật. Trước khi bật, operator cần chấp nhận rằng alert rows có thể được ghi ngay ở chu kỳ đánh giá đầu tiên.

### Quy trình rollback an toàn

- Migration lỗi trong transaction: dừng, xác minh history/schema, không khởi động workers.
- Sau khi chạy: tắt cả hai worker bằng cấu hình off, dừng/restart WebAPI có kiểm soát; kiểm tra trạng thái và giữ bản backup bất biến.
- Có thể dùng `Down` migration đã review để bỏ index/cột và trả history về migration 7 nếu cần; thao tác này làm mất `ResolutionType`/`ConditionRecoveredAtUtc` đã tạo sau deploy nhưng giữ các hàng Alerts khác và sensor telemetry.
- Không restore backup đè lên live DB trong khi telemetry có thể đã phát sinh sau backup vì sẽ làm mất telemetry mới. Restore backup chỉ trên database/files mới; mọi restore live cần kế hoạch riêng bảo toàn dữ liệu và approval khác.
- Command creation/dispatch vẫn false; không gửi command trong deploy/rollback.

## 9. Browser/runtime gaps, Git, verdicts

`git diff --check`: PASS (chỉ cảnh báo CRLF/LF của hai trang frontend). Appsettings JSON parse và masked secret scan trên changed files: PASS; scan không in giá trị credential. Branch/HEAD không thay đổi; chưa commit/push/merge tại thời điểm tạo report.

| Gate | Kết quả |
|---|---|
| `INDEPENDENT_BACKEND_REGRESSION` | PASS — clean copy, source manifest khớp; 250/250 |
| `FULL_SQL_FIXTURE_REGRESSION` | PASS — 20 SQL integration tests thuộc suite 250/250, disposable LocalDB only |
| `LIVE_DB_READONLY_PREFLIGHT` | PASS — SmartFarmMiniDb chỉ SELECT |
| `DUPLICATE_ACTIVE_ALERTS` | 0 nhóm tại preflight |
| `MIGRATION_8_REHEARSAL` | PASS — backup/restore và clone migration |
| `WORKER_ACTIVATION_CONFIGURATION` | PASS — default-off, dual opt-in, physical schema fail-closed |
| `ISOLATED_AGGREGATION_RUNTIME` | PASS — clone-only 90 batches; 63/63 match raw SQL; restart idempotent |
| `ISOLATED_ALERT_RUNTIME` | PASS — clone-only evaluation/restart; fixture alerts được phân loại rõ |
| `BROWSER_ACCEPTANCE` | BLOCKED — Chrome trust bridge chưa trusted |
| `INDEPENDENT_QA` | PASS cho source review và TRX audit; QA agent không tự rerun full tests/browser |
| `LIVE_ACTIVATION_READY` | YES — kỹ thuật sẵn sàng cho bước phê duyệt; chưa thực thi |
| `OPERATOR_APPROVAL_REQUIRED` | YES |
| `SPRINT_4_READY_FOR_PR` | YES cho code/tests; Browser acceptance vẫn là known limitation |
| `SPRINT_3B_PHYSICAL_CALIBRATION` | DEFERRED |
| `ACTUATOR_CONTROL` | NO-GO |

**Chưa thực hiện:** apply migration 8 lên `SmartFarmMiniDb`, restart Development Backend, bật workers live hoặc chạy live backfill. Chờ một lần phê duyệt rõ ràng của operator cho toàn bộ scope bên dưới.

## 10. Phê duyệt cần thiết trước live activation

Nếu đồng ý, xác nhận rõ một lần cho tất cả các bước sau trên đúng `(localdb)\MSSQLLocalDB` / `SmartFarmMiniDb`:

1. Tạo backup mới COPY_ONLY/CHECKSUM, `RESTORE VERIFYONLY`/`FILELISTONLY` và chạy lại identity/preflight ngay trước thay đổi.
2. Áp dụng **chỉ** `20261204120000_AddTelemetryAlertResolutionAndActiveIndex`.
3. Restart Development WebAPI trong maintenance window đã thống nhất.
4. Bật `SensorAggregation` và `AlertEngine` theo dual opt-in, giữ command creation/dispatch false và ACK off.
5. Chạy bounded 90-day aggregation backfill và thực hiện hậu kiểm schema/data/worker/command safety.

Nếu phê duyệt, vui lòng cung cấp maintenance window và ghi: **“Tôi phê duyệt live activation đúng 5 bước trong báo cáo Sprint 4B.”** Chưa có thao tác ghi live nào được thực hiện khi chưa có xác nhận này.
