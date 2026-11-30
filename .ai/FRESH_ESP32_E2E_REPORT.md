# Smart Farm Mini — Fresh ESP32 Dashboard E2E Report

**Ngày:** 26/11/2026  
**Branch:** feature/iot-end-to-end-integration  
**Database đích:** SmartFarmMini_E2E_Fresh_20261126

## Kết luận

| Hạng mục | Kết quả | Bằng chứng |
|---|---|---|
| Tạo DB fresh và migrations | PASS | DB chưa tồn tại trước khi tạo; 14 bảng, đủ 7 EF migration records, EF no-op báo up to date. |
| Account và xác thực | PASS | Register, Login, GET /api/Auth/me thành công. |
| Đăng ký device/quyền sở hữu | PASS | POST /api/Devices tạo duy nhất FARM-ESP32-001, active và thuộc account mới. |
| Backend MQTT | PASS | Health đúng DB; EMQX Connected qua TLS/8883; SUBACK GrantedQoS1; command dispatch và ACK subscription đều tắt. |
| Browser Dashboard/SignalR | PASS | Browser MCP đăng nhập; dashboard/API thành công; SignalR WebSocket Connected; dashboard tồn tại sau refresh. |
| Telemetry phần cứng | BLOCKED / NOT VERIFIED | Không có reading mới; thiết bị offline và LastSeenAtUtc NULL. |
| SQL persistence và sensor values | NOT VERIFIED | Không có telemetry thực tế để kiểm chứng; dashboard hiển thị --. |
| Điều khiển phần cứng | NOT RUN | Không gửi MQTT command, không flash, không kích actuator. |

**Kết luận demo:** Database, account/device, Backend, MQTT telemetry subscription và dashboard shell đã sẵn sàng. Chưa thể xác nhận luồng ESP32 → Backend → Database → giá trị Dashboard do chưa quan sát được telemetry mới từ ESP32.

## 1. Database và migrations

- Windows identity: LAPTOP-UKV16E8V\Lenovo. LocalDB MSSQLLocalDB đang Running; SQL Server: LAPTOP-UKV16E8V\LOCALDB#EF965CAD.
- Truy vấn chỉ đọc trên master xác nhận DB_ID(SmartFarmMini_E2E_Fresh_20261126) là NULL trước khi tạo.
- Tạo riêng SmartFarmMini_E2E_Fresh_20261126; DB ONLINE, ID phiên kiểm thử là 38.
- Lệnh EF dùng connection string ghim vào đúng DB fresh. Áp dụng 7 migrations:
  1. 20261105051702_InitialCreate_v2
  2. 20261113150000_SensorReadingCompatibilityFix
  3. 20261122120000_AddGoogleAuthColumns
  4. 20261124120256_CanonicalSchemaAlignment
  5. 20261124120435_IdentityKeyAndSoftDeleteIndex
  6. 20261124121439_RefreshTokenExpiryInvariant
  7. 20261125012849_AddDeviceCommandDispatchLeases
- Hậu kiểm: 14 bảng, 7 dòng __EFMigrationsHistory, unique index IX_Devices_DeviceCode tồn tại. EF update chạy lại báo không có migration pending.
- Backend build: dotnet build backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --no-restore -v:minimal — PASS, 0 warning, 0 error. Lần build đầu bị khóa DLL bởi WebAPI cũ; sau khi dừng đúng process chiếm cổng 5206, build thành công.

Không chạy SQL/EF nhắm SmartFarmMiniDb hoặc SmartFarmMini_E2E_20261125_9C4A. Các truy vấn và migration của tác vụ này chỉ nhắm master để kiểm tra tên DB mới hoặc database fresh. Không truy vấn nội dung các DB cũ do giới hạn yêu cầu.

## 2. Account và device

- Account mới: UserId 2a012ae8-5740-4228-b8ec-470925f29426; UserName farm_e2e_449450773a06422ca70ebff12a0ac991; email farm-e2e-449450773a06422ca70ebff12a0ac991@example.test.
- Register, Login và GET /api/Auth/me: PASS. SQL hậu kiểm trên DB fresh xác nhận đúng 1 account, email confirmed và không lockout.
- Mật khẩu được sinh ngẫu nhiên, lưu mã hóa DPAPI trong LocalAppData ngoài repository; không đưa password/token vào báo cáo.
- Tạo device qua POST /api/Devices bằng JWT của account mới, không insert SQL:
  - DeviceId: e09c17e1-ba4e-4fd2-ad94-e36f60970aa7
  - DeviceCode: FARM-ESP32-001
  - OwnerId: 2a012ae8-5740-4228-b8ec-470925f29426
  - IsActive=true; device code xuất hiện đúng một lần.

## 3. Backend và MQTT

- Backend: http://127.0.0.1:5206.
- /health/ready HTTP 200: Ready; databaseName chính xác là SmartFarmMini_E2E_Fresh_20261126.
- MQTT broker w9d01192.ala.asia-southeast1.emqxsl.com:8883, TLS bật, backend username đúng; password chỉ đọc trong bộ nhớ từ .NET User Secrets.
- TelemetryTopicFilter: smartfarm/device/FARM-ESP32-001/telemetry.
- SUBACK: GrantedQoS1; MQTT Connected.
- CommandDispatchEnabled=false; acknowledgement subscription disabled.
- Sau khi đặt TelemetryDeviceCode=FARM-ESP32-001, health báo device active và telemetryReady=true.
- Log cho thấy kết nối/subscription nhưng không có telemetry nhận được. Không query/claim/publish command.

## 4. Browser Dashboard

- Frontend gốc frontend/smartfarm-web tại http://127.0.0.1:5173; VITE_API_BASE_URL trỏ http://127.0.0.1:5206.
- Browser MCP đăng nhập được bằng account mới. Auth, Dashboard summary/system-health, Devices và SignalR negotiate trả thành công; UI báo Backend Healthy, MQTT Connected, SignalR Connected. Refresh giữ Dashboard.
- Device selector hiển thị FARM-ESP32-001; trạng thái thiết bị offline.
- Cổng thử 5174 bị CORS vì API allowlist chỉ có 5173. Chuyển frontend về 5173 đã giải quyết mà không sửa/nới CORS.
- Các sensor cards vẫn là -- vì chưa có reading; không thể xác nhận giá trị hoặc realtime telemetry.
- Google Sign-In widget trả HTTP 403 do localhost origin chưa có trong Google OAuth client. Email/password đăng nhập hoạt động; lỗi Google Sign-In không chặn luồng E2E hiện tại.

## 5. Telemetry và persistence

Quan sát read-only 30 giây trong DB fresh, ba snapshot cách nhau 10 giây:

| Snapshot UTC | ReadingCount | IsOnline | LastSeenAtUtc |
|---|---:|---:|---|
| 2026-11-26 08:15:46 | 0 | false | NULL |
| 2026-11-26 08:15:56 | 0 | false | NULL |
| 2026-11-26 08:16:06 | 0 | false | NULL |

SensorReadings tổng cộng 0; chưa có AirTemperature, AirHumidity hoặc WaterLevel. Backend đã subscribe đúng topic nhưng chưa nhận message. Không đủ bằng chứng để xác định ESP32 mất nguồn, Wi-Fi, MQTT hay chưa publish; cần xem Serial Monitor và trạng thái nguồn. Không dùng simulator, không publish telemetry/command, không thao tác actuator.

## 6. Source change và QA

- Thay đổi source duy nhất: frontend/smartfarm-web/src/services/signalr-service.ts. Browser DevTools xác nhận SignalR Information logging ghi URL WebSocket có thể chứa bearer token. Hạ mức logging xuống Warning; không đổi cơ chế token hoặc kết nối.
- Frontend typecheck: npm run typecheck — PASS.
- Frontend tests: npm test — PASS, 8/8 test files, 28/28 tests.
- Independent QA review diff và tự chạy lại typecheck/tests: PASS.
- Browser MCP mở tab mới sau sửa: dashboard/SignalR Connected; không còn log Information chứa URL WebSocket. Còn lỗi 403/FedCM của Google Sign-In.
- Independent QA xác minh DB fresh có đủ 7 migrations, một account, một device active đúng owner, readings=0, device offline và health flags đúng: PASS. QA agent không chạy Browser MCP riêng; browser result là kiểm thử trực tiếp của Orchestrator.
- Không commit, push hoặc merge. Artifact reassignment có trước tác vụ được giữ nguyên.

## Việc còn lại

1. Cấp nguồn ESP32 đang dùng firmware TelemetryOnly=true và quan sát nó kết nối EMQX; không cần flash cho bước quan sát.
2. Kiểm tra Serial Monitor xác nhận Wi-Fi/MQTT và publish telemetry; không gửi command.
3. Xác nhận AirTemperature, AirHumidity, WaterLevel vào SensorReadings, LastSeenAtUtc cập nhật và thiết bị Online.
4. Sau khi có readings, refresh Dashboard và xác nhận sensor values cùng lần cập nhật realtime kế tiếp.
5. Nếu cần Google Sign-In trên localhost, cấu hình đúng origin trong OAuth client.

**GO:** fresh DB/account/device, Backend MQTT subscription, dashboard login và SignalR transport.  
**BLOCKED / NOT VERIFIED:** telemetry ESP32 thật → persistence → sensor values Dashboard.  
**NO-GO:** pump/actuator control; không được kiểm thử trong tác vụ này.

