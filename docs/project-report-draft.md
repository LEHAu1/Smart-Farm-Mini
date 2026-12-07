# BÁO CÁO ĐỒ ÁN — SMART FARM MINI

> **Bản nháp học thuật — cập nhật 07/12/2026.** Tổng hợp từ source và báo cáo hiện có. Thay các trường [ ... ] theo mẫu trường và bổ sung ảnh thật trước khi nộp. Chức năng thiết kế nhưng chưa được kiểm chứng phần cứng được ghi rõ là chưa xác minh.

**Trường/Khoa:** [Tên trường/khoa]  
**Học phần:** [Tên học phần]  
**Giảng viên hướng dẫn:** [Họ tên]  
**Sinh viên:** [Họ tên, mã sinh viên]  
**Thời gian:** [Học kỳ/năm học]

## Tóm tắt

Smart Farm Mini là hệ thống IoT quy mô nhỏ để thu thập dữ liệu cảm biến, lưu lịch sử, theo dõi cảnh báo và hiển thị số liệu trên Dashboard. ESP32 gửi telemetry qua MQTT đến ASP.NET Core Web API. Backend xác thực dữ liệu, lưu SensorReading bằng Entity Framework Core/SQL Server, rồi phát cập nhật tới trình duyệt qua SignalR. Frontend React/TypeScript cung cấp xác thực, quản lý thiết bị, Dashboard, Sensors, Alerts, Irrigation và camera monitoring.

Các checkpoint HIL trước đây đã xác nhận telemetry từ ESP32, broker, backend, SQL và Dashboard đối với nhiệt độ/độ ẩm không khí cùng trạng thái phao. Tổng hợp lịch sử theo giờ và cảnh báo telemetry có kiểm thử tự động và bằng chứng vận hành. Sprint 5A bổ sung camera software MVP và firmware tham chiếu; Browser acceptance còn bị chặn và camera vật lý chưa xác minh. YL-69 hiện chỉ cung cấp ADC thô, chưa hiệu chuẩn theo đất. Dù repository có rule CRUD và command queue, điều khiển bơm thật, edge safety và automatic irrigation chưa được nghiệm thu. ACTUATOR_CONTROL vẫn NO-GO.

**Từ khóa:** IoT, ESP32, MQTT, ASP.NET Core, SQL Server, SignalR, telemetry, cảnh báo, camera.

## 1. Giới thiệu

### 1.1 Bối cảnh và vấn đề

Theo dõi cây trồng thủ công khó phát hiện biến động môi trường, mất kết nối node hoặc trạng thái nước. Đồ án xây dựng một đường dữ liệu có thể quan sát và kiểm tra: thiết bị → MQTT broker → backend → database → giao diện realtime.

### 1.2 Mục tiêu

- Thu thập và lưu telemetry từ node ESP32.
- Cung cấp API, xác thực và quản lý thiết bị theo quyền sở hữu.
- Hiển thị dữ liệu mới qua Dashboard/SignalR và xem lịch sử.
- Phát hiện một số trạng thái vận hành như thiết bị offline, dữ liệu cũ và nước thấp.
- Bổ sung nền tảng camera monitoring có owner scope và giới hạn tài nguyên.
- Giữ điều khiển vật lý fail-closed cho tới khi hoàn tất kiểm chứng an toàn.

### 1.3 Phạm vi

**Có bằng chứng:** auth, device management, telemetry MQTT, SQL persistence, SignalR, Dashboard, sensor history/aggregates, alerts; camera API/UI/software và firmware reference đã build.

**Chưa nghiệm thu:** SoilMoisture đã hiệu chuẩn; WaterTemperature vật lý; camera stream vật lý; browser acceptance camera; automatic irrigation fail-safe; bơm/relay thật.

**Ngoài phạm vi:** nhận diện bệnh cây bằng AI, time-lapse, continuous video recording, triển khai camera công khai.

## 2. Yêu cầu hệ thống

### 2.1 Chức năng

| ID | Yêu cầu | Bằng chứng hiện có |
|---|---|---|
| FR-01 | Đăng ký/đăng nhập và API được bảo vệ | Backend tests và Browser acceptance trước đây; cần acceptance cuối cùng theo ngày nộp. |
| FR-02 | Quản lý thiết bị thuộc tài khoản | API/UI và test authorization/ownership. |
| FR-03 | Nhận telemetry, kiểm tra contract và lưu reading | HIL trước đây PASS cho AirTemperature, AirHumidity, WaterLevel; duplicate message đã được test E2E trước đó. |
| FR-04 | Cập nhật Dashboard realtime, giữ dữ liệu sau reload | HIL/Browser checkpoint trước đây PASS. |
| FR-05 | Sensor history và hourly aggregates | Raw history tối đa 7 ngày; aggregate API tối đa 90 ngày. |
| FR-06 | Alert list/filter/ack/recovery | Sprint 4 reports ghi nhận source, test và runtime evidence. |
| FR-07 | Camera list/detail/status/stream/snapshot | Software source/tests/build PASS; browser và camera thật chưa xác minh. |
| FR-08 | Quản lý irrigation rules/logs | CRUD/UI có; không có nghĩa automatic physical control đã hoàn tất. |
| FR-09 | Manual pump request | Command queue/API có trong source; Development demo giữ creation/dispatch tắt, không xác nhận bơm hoạt động. |

### 2.2 Phi chức năng

Bảo mật owner-scoped, secrets ngoài source; fail-closed khi control disabled; UTC timestamps; idempotent/deduplication; pagination và bounded I/O; automated tests dùng fixtures cô lập.

## 3. Tác nhân và use cases

Tác nhân: người dùng đã xác thực; ESP32 telemetry node; MQTT broker; backend; ESP32-CAM tương lai; synthetic provider chỉ cho Testing.

Use case chính: đăng nhập → chọn thiết bị của mình → nhận telemetry → xem Dashboard/History → xử lý cảnh báo. Camera use case: quản lý metadata camera và xem status/stream/snapshot thông qua backend proxy. Tưới: quản lý rule/log/command workflow phần mềm; không mô tả là hệ thống tự tưới đã được xác minh.

~~~mermaid
flowchart LR
  User[Người dùng] --> Auth[Đăng ký / đăng nhập]
  User --> UI[Dashboard / Sensors / Alerts]
  ESP[ESP32 telemetry] -->|MQTT QoS 1| Broker[EMQX / Mosquitto]
  Broker --> API[ASP.NET Core Web API]
  API --> DB[(SQL Server)]
  API -->|SignalR| UI
  User --> CamUI[Camera UI]
  API -->|Authenticated private proxy| Cam[ESP32-CAM reference]
~~~

## 4. Kiến trúc

Backend chia thành SmartFarm.Domain, SmartFarm.Application, SmartFarm.Infrastructure, SmartFarm.WebAPI và SmartFarm.UnitTests. Domain chứa entity/rules; Application chứa service/contracts/DTO; Infrastructure cài EF Core, repositories, MQTT và storage; WebAPI là REST/SignalR composition root. Camera source chỉ do operator cấu hình phía server, không nhận URL tùy ý từ browser.

## 5. Cơ sở dữ liệu

SmartFarmDbContext ánh xạ Identity và các nhóm: RefreshTokens, Devices, SensorReadings, SensorReadingAggregates, IrrigationRules, IrrigationLogs, Alerts, DeviceCommands, SystemLogs, Cameras, CameraSnapshots.

| Nhóm | Vai trò |
|---|---|
| AppUser / Devices | Chủ sở hữu và danh tính thiết bị. |
| SensorReadings / Aggregates | Mẫu thô và tổng hợp theo giờ. |
| Alerts | Cảnh báo theo thiết bị, trạng thái resolve. |
| IrrigationRules / Logs | Cấu hình và nhật ký tưới; không chứng minh automatic control. |
| DeviceCommands | Pending/expiry/lease/attempt/ACK/completion lifecycle; runtime demo disabled. |
| Cameras / CameraSnapshots | Metadata; JPEG đặt ngoài SQL trong private storage. |

~~~mermaid
erDiagram
  APP_USERS ||--o{ DEVICES : owns
  DEVICES ||--o{ SENSOR_READINGS : produces
  DEVICES ||--o{ SENSOR_READING_AGGREGATES : summarized_as
  DEVICES ||--o{ ALERTS : raises
  DEVICES ||--o{ IRRIGATION_RULES : configures
  DEVICES ||--o{ IRRIGATION_LOGS : records
  DEVICES ||--o{ DEVICE_COMMANDS : receives
  APP_USERS ||--o{ CAMERAS : owns
  DEVICES o|--o{ CAMERAS : associated_same_owner
  CAMERAS ||--o{ CAMERA_SNAPSHOTS : metadata
~~~

ERD trên là khái quát; trước khi nộp phải đối chiếu cột, PK/FK/index từ migration/snapshot. Migration camera 20261205100738_AddCameraMonitoring đã rehearsal trên LocalDB disposable; chưa áp dụng live database theo báo cáo Sprint 5A.

## 6. API và realtime

Nhóm API tiêu biểu: /api/Auth/*, /api/Devices, /api/devices/{id}/sensors/latest|history|aggregates, /api/alerts, /api/devices/{id}/irrigation-rules, /api/irrigation-logs, /api/devices/{id}/commands, /api/cameras. Chi tiết request/response xem docs/frontend-api-mapping.md.

SignalR đẩy telemetry/status về client. Dashboard đã được HIL xác nhận cập nhật không reload ở checkpoint trước. Không dùng MQTT PUBACK làm bằng chứng UI nhận dữ liệu hay actuator đã hoàn thành.

## 7. MQTT và telemetry

Telemetry topic: smartfarm/device/{deviceCode}/telemetry. Mẫu gồm messageId, sensorType, value, unit, recordedAtUtc. Broker authentication/ACL được cấu hình ngoài source. QoS 1 xác nhận giao nhận broker-level, không xác nhận hành động vật lý.

Development HIL trước đây xác minh luồng ESP32 → EMQX → backend → SQL → Dashboard. MQTT command/ACK contract tồn tại trong source nhưng điều khiển vật lý hiện NO-GO.

## 8. Phần cứng và sensors

Theo firmware/esp32-controller/README.md, demo gồm ESP32 DevKit V1, DHT11, YL-38/YL-69 raw ADC và phao.

| Sensor | Trạng thái |
|---|---|
| AirTemperature (DHT11) | Telemetry/persistence/dashboard được HIL xác minh trong checkpoint trước. |
| AirHumidity (DHT11) | Telemetry/persistence/dashboard được HIL xác minh trong checkpoint trước. |
| WaterLevel (float switch) | Nhị phân 0/100; HIL transition PASS có điều kiện; không phải phần trăm liên tục. |
| SoilMoisture (YL-69) | Raw ADC/diagnostic; chưa có mốc đất khô/ẩm để xác minh calibration. |
| WaterTemperature | Chưa có DS18B20 trong sơ đồ demo hiện tại. |

ESP32-CAM reference hướng tới AI Thinker/OV2640, health, authenticated JPEG snapshot và bounded MJPEG. PlatformIO build PASS không chứng minh board/stream thật. Bearer token đi qua HTTP nên chỉ dùng LAN cô lập tin cậy; không mở port ra Internet.

## 9. Irrigation workflow và safety

Source có rule CRUD, threshold/target/interval/max-duration metadata, logs, device command queue, expiry, dispatch leases và ACK lifecycle. Đây không đồng nghĩa rule evaluator an toàn hoặc edge fail-safe đã được nghiệm thu. Development evidence giữ CommandCreationEnabled=false, CommandDispatchEnabled=false, ACK subscription disabled. Không publish command, không kích relay/bơm.

Các bước tiếp theo cần kiểm chứng stale/offline/water-level/calibration gates, idempotency, max runtime, stop priority, concurrency và simulated actuator trước mọi physical bench test.

## 10. Bảo mật

- JWT-protected endpoints và owner scoping.
- MQTT/provider secrets lấy từ secret store/environment; không đưa vào Git/report.
- Camera outbound destination là IP private operator-allowlisted, redirect disabled, kích thước/thời gian/concurrency/storage có giới hạn.
- Command flags fail-closed; worker có opt-in và schema guard.
- Migration chạy kiểm soát; camera migration mới chỉ rehearsal trên disposable DB.
- Camera không public; MQTT ACK không được diễn giải thành pump completion.

## 11. Kiểm thử và kết quả

Sprint 5A snapshot:
- Backend: 248 passed, 21 skipped, 0 failed; build PASS; cảnh báo NU1900 do NuGet vulnerability feed không truy cập được.
- SQL camera fixture: 1/1 PASS trên disposable LocalDB; 9 migrations, persistence, same-owner FK, rollback/reapply; fixture retained.
- Frontend: 139 tests PASS; typecheck và production build PASS; còn warning chunk 3D lớn.
- Firmware PlatformIO: PASS; QA độc lập rebuild PASS; không flash.
- Independent QA source/security review PASS; Backend test rerun independent BLOCKED do DLL lock/testhost timeout.
- Browser camera acceptance BLOCKED do Chrome bridge trust; không bypass.

HIL telemetry, alert, aggregation và refresh persistence là bằng chứng historical từ Sprint 4 reports; không tuyên bố đã chạy lại trong Sprint 5A. Cần chèn bảng test cuối và link artifacts nếu có trước khi nộp.

## 12. Hạn chế và hướng phát triển

Camera browser/runtime và physical chưa kiểm chứng; soil calibration chưa có ADC samples; WaterTemperature chưa tích hợp; irrigation safety/control chưa nghiệm thu. Hướng phát triển: complete manual command lifecycle bằng simulated actuator; automatic dry-run evaluator với owner/freshness/water-level/calibration/cooldown/hysteresis gates; camera browser acceptance; camera LAN test; soil calibration measurements; sau cùng là bench test relay/pump khi được phê duyệt.

## 13. Kết luận

Hệ thống đã có nền tảng telemetry monitoring và phân tích dữ liệu, cùng module alerts, irrigation metadata/workflow và camera software. Bằng chứng phần mềm và vật lý có mức độ khác nhau: sensors cơ bản đã HIL-verified trước đây; ESP32-CAM hiện chỉ build reference; SoilMoisture calibration và actuator control chưa xác minh. Báo cáo cuối cần cập nhật Sprint 5 và irrigation evidence mới, giữ đúng ranh giới software versus hardware.

## Phụ lục — ảnh cần chụp

- [HÌNH 1 — Sơ đồ phần cứng thật và pin mapping đã kiểm tra]
- [HÌNH 2 — Dashboard telemetry thật; che dữ liệu cá nhân cần thiết]
- [HÌNH 3 — Sensors history/aggregate]
- [HÌNH 4 — Alerts list/summary]
- [HÌNH 5 — Camera UI; gắn nhãn synthetic nếu test provider]
- [HÌNH 6 — Test/CI results]
- [HÌNH 7 — Camera board/stream thật; chỉ sau hardware verification]

