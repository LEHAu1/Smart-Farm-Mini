# Smart Farm Mini — Sprint 4C Live Activation Report

**Ngày:** 05/12/2026 (Asia/Saigon)
**Nhánh:** feature/sensor-analytics-alerts
**HEAD lúc bắt đầu:** ebeb3eafc6992fe069a68372a3d37637f627b648
**SQL target:** (localdb)\MSSQLLocalDB / SmartFarmMiniDb

> **Lưu ý lịch sử:** Đây là snapshot tại thời điểm live activation, trước Sprint 4 final hotfix. Các kết luận `BROWSER_ACCEPTANCE_BLOCKED` và `SOILMOISTURE_DISPLAY_CHECK_FAIL` bên dưới đã được cập nhật sau đó: xem `.ai/SMARTFARM_SPRINT4_LIVE_ACTIVATION_REPORT.md` và `.ai/SMARTFARM_SPRINT4_ANALYTICS_ALERTS_REPORT.md` để biết kết quả hotfix/Browser mới nhất.

## Kết luận

- **LIVE_DATABASE_MIGRATION_PASS** — migration 8 được áp dụng bằng EF Core; hậu kiểm đạt.
- **DEVELOPMENT_RUNTIME_READY** — WebAPI 5205 Ready, MQTT TLS/8883 và telemetry subscription hoạt động; hai worker đã bật bằng biến môi trường chỉ trong tiến trình này.
- **AGGREGATION_LIVE_PASS** — 78 bucket raw hoàn chỉnh được đối chiếu với 78 bucket lưu; không thiếu, mồ côi hoặc sai thống kê.
- **ALERT_LIVE_PASS_WITH_LIMITS** — alert live phù hợp trạng thái thiết bị quan sát được; chưa kiểm thử mọi loại cảnh báo vật lý.
- **BROWSER_ACCEPTANCE_BLOCKED** — Chrome Browser MCP trả privileged native pipe bridge is not available; browser-client is not trusted.
- **SOILMOISTURE_DISPLAY_CHECK_FAIL** — Dashboard formatter không công bố phần trăm khi thiếu cờ calibration, nhưng trang Sensors hiện có nhánh hiển thị giá trị raw nếu telemetry có số. Cần sửa UI và kiểm tra bằng browser trước khi tuyên bố phần trình bày đất đạt.
- **ACTUATOR_CONTROL: NO-GO** — không tạo/publish command, không bật bơm/relay, không flash firmware.

## 1. Phạm vi và preflight

Thực hiện đúng các thao tác live được phê duyệt: backup mới, chỉ áp dụng migration 20261204120000_AddTelemetryAlertResolutionAndActiveIndex, khởi động Development WebAPI, bật hai telemetry workers theo dual opt-in và kiểm chứng backfill/hậu kiểm. Không chạy lại migration 1–7, không adoption lại history, không reset DB.

- Branch lúc bắt đầu là feature/sensor-analytics-alerts; HEAD là ebeb3eafc6992fe069a68372a3d37637f627b648.
- Cổng 5205 không có listener trước bảo trì; tiến trình dotnet ứng dụng không chạy. Không có database writer ứng dụng đang hoạt động.
- Kết nối explicit (localdb)\MSSQLLocalDB xác nhận database SmartFarmMiniDb ONLINE, MDF C:\Users\Lenovo\SmartFarmMiniDb.mdf, LDF C:\Users\Lenovo\SmartFarmMiniDb_log.ldf.
- SQL Server identity tại phiên này: LAPTOP-UKV16E8V\LOCALDB#8820EF56 (LocalDB instance có suffix runtime khác với snapshot cũ; endpoint instance vẫn là MSSQLLocalDB).
- Có đúng 7 migration records trước thao tác; migration 8 duy nhất còn thiếu. Không có duplicate unresolved alert groups. Hai cột migration 8 và index đích chưa tồn tại.
- Disk C còn khoảng 22.16 GB; đường dẫn backup mới chưa tồn tại.
- EF-generated SQL script từ migration source có SHA-256 E9C9ECA04DF9FE954FDE38B8E19346EF521518A37FA417D70901B9C3138E7256, trùng hash rehearsal. Script chỉ thêm hai cột nullable, kiểm tra duplicate unresolved alert, tạo filtered unique index IsResolved=0, và ghi migration history.

### Baseline ngay trước backup

| Bảng | Số dòng | Fingerprint CHECKSUM_AGG |
|---|---:|---:|
| AspNetUsers | 3 | -2114743516 |
| Devices | 3 | 178941739 |
| SensorReadings | 18,394 | 1308412430 |
| DeviceCommands | 5 | 1899726819 |
| RefreshTokens | 44 | -454497465 |
| Alerts | 0 | NULL (rỗng) |
| SensorReadingAggregates | 0 | NULL (rỗng) |

Năm DeviceCommands đều Pending (enum value 1), đã hết hạn; attempts=0, lease owner/until rỗng. Payload không được chọn/in.

## 2. Backup

- COPY_ONLY + CHECKSUM: **PASS**.
- RESTORE VERIFYONLY WITH CHECKSUM: **PASS**; RESTORE FILELISTONLY: **PASS**.
- File: C:\Users\Lenovo\SmartFarmMini_S4C_20261205_1a68b44058d845ddbc41bc09b5bea45a.bak.
- Kích thước: **12,374,016 bytes**.
- SHA-256: 86BA794F617FBDDDFAB4ADCB4E33454ED2C3028FE27CDE736B7F66AF8880E232.
- Logical files trong backup khớp MDF/LDF của SmartFarmMiniDb; không restore hay ghi đè database.

## 3. Migration 8 và hậu kiểm schema

EF Core database update được ghim tường minh vào (localdb)\MSSQLLocalDB / SmartFarmMiniDb và chỉ target migration 8. EF báo Applying migration 20261204120000_AddTelemetryAlertResolutionAndActiveIndex, hoàn tất Done.

- History: đúng **8** records; migration 8 hiện diện, không migration nào khác được thêm.
- Alerts.ResolutionType: tinyint NULL.
- Alerts.ConditionRecoveredAtUtc: datetimeoffset NULL.
- UX_Alerts_Active_DeviceId_AlertCode: unique, filter ([IsResolved]=(0)).
- Duplicate unresolved groups: 0.
- Không có dữ liệu nghiệp vụ nào được update/delete bởi migration.

Counts và fingerprints sau migration trùng baseline: 3 users, 3 devices, 18,394 readings tại snapshot post-migration, 5 commands, 44 refresh tokens, 0 alerts trước khi alert worker đánh giá, 0 aggregates trước khi aggregation worker chạy. Fingerprint các bảng nghiệp vụ giữ nguyên. Cảnh báo EF CommandStatus sentinel đã tồn tại từ trước, không làm migration thất bại.

## 4. Development runtime và command safety

WebAPI được chạy bằng normal launch profile http trên 5205. Hai cờ worker được bật qua environment variables của tiến trình: RuntimeWorkers:EnableInDevelopment=true, SensorAggregation:Enabled=true, AlertEngine:Enabled=true. Không sửa appsettings/launchSettings defaults. Safety overrides vẫn false: command creation, MQTT dispatch, ACK subscription.

GET /health/ready trả:

- status=Ready, database=Ready, databaseName=SmartFarmMiniDb.
- MQTT Connected qua TLS/8883, Backend principal được nhận diện đúng; telemetry filter smartfarm/device/FARM-ESP32-001/telemetry, GrantedQoS1, telemetryReady=true.
- Alert engine và aggregation: configured/enabled/status true/true/Enabled.
- Command creation=false, command dispatch=false, acknowledgement subscription=false.

Reading count tăng tự nhiên từ 18,394 lên 18,517 sau runtime restart. Tại hậu kiểm, FARM-ESP32-001 online; latest AirTemperature 28.8°C, AirHumidity 69.6%, WaterLevel 100% (mẫu lúc 03:41:27Z). SoilMoisture cuối cùng là raw 0.00% từ 22/11/2026; không có mẫu calibration vật lý mới.

Năm command legacy vẫn status Pending, đều expired, tổng attempts=0, lease count=0; command fingerprint không đổi. Không truy vấn payload, không tạo/publish lệnh.

## 5. Live aggregation

Worker hoàn tất bounded 90-day startup pass. Đối chiếu độc lập bằng raw SQL theo cửa sổ [2026-09-06 03:00Z, 2026-12-05 03:00Z):

- Raw hourly keys: **78**; aggregates: **78**.
- Missing: **0**; orphan: **0**; sai Avg/Min/Max/Count/Unit: **0**.
- Average được so sánh ở độ chính xác decimal lưu trữ (2 chữ số); WaterLevel dùng Min làm giá trị nội bộ, API/UI không được trình bày thành trung bình liên tục.
- Các bucket chỉ xuất hiện khi có raw readings; không tạo giờ rỗng.
- Mẫu mới trong giờ hiện tại chưa phải bucket hoàn chỉnh và không được bịa thành aggregate.

30-day aggregate API yêu cầu authentication. Do Browser MCP chưa trusted và không dùng token/credential thay thế, đối chiếu API với SQL **BLOCKED**; xác minh SQL và repository/unit-test evidence vẫn PASS.

## 6. Live alert evaluation

Quan sát database sau các chu kỳ đầu:

- FARM-ESP32-003: offline từ heartbeat 23/11; một DEVICE_OFFLINE, Critical, unresolved; owner relationship hợp lệ.
- FARM-ESP32-001: một DEVICE_OFFLINE Critical được tạo lúc worker khởi động khi thiết bị chưa reconnect, sau đó được tự resolve lúc 2026-12-05 03:35:08Z với ResolutionType=2 khi thiết bị gửi heartbeat/telemetry trở lại. Owner relationship hợp lệ.
- Duplicate active alert groups: 0.
- FARM-ESP32-001 có AirTemperature type 2, AirHumidity type 3, WaterLevel type 5 mới lúc 03:40Z; WaterLevel raw samples trong 24h đều 100%. Không có stale-air hoặc low-water alert được mong đợi theo trạng thái này.
- SensorType 1 là SoilMoisture và dữ liệu của nó cũ/không hiệu chuẩn; alert engine không đưa cảm biến này vào danh sách expected sensors.
- Không thao tác acknowledge, không làm giả điều kiện low-water/offline. Failure/recovery còn lại chỉ có bằng chứng fixture, không coi là live HIL.

## 7. Frontend và Browser MCP

- .env.local tồn tại; giá trị API base đã được kiểm tra kín và trỏ Development 5205. Không sửa file.
- Vite normal dev server chạy trên 5173; HTTP GET /, /sensors, /alerts đều trả 200 với SPA HTML; log Vite có ready message và không có compile-error pattern.
- **Browser MCP BLOCKED:** Chrome extension bridge báo chưa trusted. Không bypass bằng browser tool khác.
- Vì chưa render UI thực tế, các route, realtime, charts, pagination, alert acknowledge, list/summary và refresh chưa được Browser E2E xác nhận trong Sprint 4C.
- Phát hiện qua source review: Dashboard dùng VITE_SOIL_MOISTURE_CALIBRATED và khi thiếu flag mặc định không cho hiển thị phần trăm; .env.local hiện không khai báo flag. Nhưng trang Sensors card hiển thị telemetry.soilMoisture trực tiếp nếu giá trị không null và không kiểm tra calibration flag. DB đang có raw SoilMoisture 0.00%, nên trang Sensors có thể trình bày số này như phần trăm dù không hiệu chuẩn. Automated test hiện chỉ xác minh trường hợp telemetry không có giá trị. Cần sửa/kiểm thử riêng trước khi Browser acceptance PASS; source không bị thay đổi trong phạm vi live activation.

## 8. Regression và independent QA

- Reuse current-source evidence vì không có source changes sau Sprint 4B: Backend **250/250 PASS**, gồm 20 SQL tests trên disposable fixtures; Frontend **115/115 PASS**, typecheck/build PASS. Các SQL fixture không dùng SmartFarmMiniDb.
- Migration command build PASS và migration thực tế đã chạy. EF warning sentinel CommandStatus không liên quan migration và được ghi nhận.
- Independent QA chạy các truy vấn read-only riêng: xác nhận 8 history rows, schema/index filter, counts/checksums, 5 command safeguards, 78/78 aggregates, WaterLevel binary và alert/device ownership/lifecycle. QA xác nhận nghi vấn stale AirTemperature ban đầu không phải defect: SensorType 1 là SoilMoisture; AirTemperature type 2 còn mới.
- Independent Browser QA không thực hiện được do trust bridge.

## 9. Còn lại

1. Operator trust/authorize Browser MCP trong Chrome; sau đó kiểm thử Sensors/Alerts bằng tài khoản demo hiện có, không gửi credentials vào chat.
2. Sửa trang Sensors để luôn hiện Chưa hiệu chuẩn khi không có calibration, bất kể raw historical value; bổ sung test với SoilMoisture raw 0.00% và chỉ hiển thị % khi calibration flag bật. Đây là thay đổi source riêng, chưa thực hiện trong thao tác live.
3. Xác minh authenticated 30-day endpoint và list/summary từ browser/API.
4. Soil calibration thực tế vẫn deferred; SoilMoisture 0.00% ngày 22/11 không phải số đo đã hiệu chuẩn hiện tại.
5. Actuator control vẫn NO-GO.

**Sprint 4C live database/runtime:** PASS. **Final UI delivery:** BLOCKED bởi Browser trust và SoilMoisture Sensors-page display finding. **Git:** không commit/push/merge thêm trong Sprint 4C; report này và cập nhật roadmap là thay đổi local mới.
