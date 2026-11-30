# Smart Farm Mini — MQTT Credential Security Hold Remediation

**Ngày:** 26/11/2026  
**Branch:** `feature/iot-end-to-end-integration`  
**Trạng thái:** `SECURITY_HOLD` — chưa xoay vòng credential, chưa đổi ACL, chưa flash.

## 1. Phân loại sự cố lộ thông tin

- **Loại credential:** mật khẩu MQTT riêng của ESP32, cấu hình dưới `MqttPassword` trong `firmware/esp32-controller/telemetry/include/config.h`.
- **Principal bị ảnh hưởng:** `smartfarm_esp32_001`.
- **Bề mặt lộ:** đầu ra lệnh/tool của phiên Codex trước và transcript được lưu theo phiên. Vì giá trị đã xuất hiện trong output, phải coi credential bị lộ và xoay vòng.
- `config.h` được ignore bởi `firmware/esp32-controller/telemetry/include/.gitignore` và không được Git track. Quét 457 tracked paths và 107 file văn bản trong `.ai`: không tìm thấy giá trị khớp trong báo cáo. Ba file test tracked có chuỗi trùng khớp chung trong ngữ cảnh auth test không liên quan MQTT; không có bằng chứng chúng chứa credential broker.
- Báo cáo này không lưu giá trị credential, không ghi token hay connection string.

### Sai lệch trong bước review

Một firmware reviewer đã nạp toàn bộ `config.h` vào bộ nhớ tiến trình để kiểm tra một số cờ an toàn, dù yêu cầu là không đọc password. Reviewer không xuất giá trị nào; không có bằng chứng về một lần phát tán khác ngoài tool output nói trên. Các lần kiểm tra tiếp theo phải tránh đọc toàn file hoặc in dòng cấu hình có thể chứa secret.

## 2. Principal và least-privilege

| Thành phần | Principal/permission | Bằng chứng và giới hạn |
|---|---|---|
| ESP32 | `smartfarm_esp32_001` | Được xác định từ tên field/config mà không hiển thị password. |
| Backend | Principal riêng `smartfarm_backend` | GET `/health/ready` lúc 09:35:41Z báo `mqttUsernameIsBackend=true`, TLS 8883 và command dispatch disabled. Backend principal khác ESP32 principal. |
| ESP32 ACL | Chỉ cần Publish vào `smartfarm/device/FARM-ESP32-001/telemetry`; không cần Subscribe, ACK, command hoặc wildcard | Cấu hình ACL này do operator cung cấp trước đó. Không truy cập EMQX ACL API/Console trong đợt này; trạng thái hiện tại chưa được xác minh độc lập tại broker. |

Quy tắc an toàn mong muốn: cho phép đúng principal ESP32 publish đúng telemetry topic của thiết bị; từ chối các topic command/ACK, subscribe, wildcard và topic thiết bị khác. Không thay ACL tự động.

## 3. Safe credential rotation procedure

Đây là kế hoạch cho operator, **chưa thực thi**:

1. Trong EMQX, tạo credential thay thế riêng cho ESP32 (tốt nhất là principal mới để có thể chuyển đổi có kiểm soát). Tạo secret ngẫu nhiên dài và chỉ lưu trong password manager/secret store; không đưa vào chat, lệnh CLI, log hoặc báo cáo.
2. Cấp cho principal mới đúng quyền Publish trên `smartfarm/device/FARM-ESP32-001/telemetry`. Không cấp Subscribe/command/ACK/wildcard và không dùng principal Backend trên ESP32. Operator xác minh ACL trực tiếp trong EMQX Console; lưu bằng chứng đã che secret.
3. Cập nhật `MqttUsername`/`MqttPassword` trong ignored `config.h` bằng editor cục bộ an toàn. Không dùng lệnh có secret literal, không chạy `type`, `Get-Content`, `Select-String` trên dòng credential; xác minh lại Git-ignore bằng `git check-ignore` và chỉ xem Git status.
4. Chạy build-only `platformio run` sau khi config được cập nhật. Đây không phải flash. Không in nội dung `config.h` khi xử lý build lỗi.
5. Yêu cầu **phê duyệt riêng** trước khi nạp firmware. Trong maintenance window đã được operator chọn, nạp đúng firmware đã build, kiểm tra Serial Monitor chỉ cho thấy kết nối/telemetry; che mọi thông tin đăng nhập. Không publish command hoặc kích actuator.
6. Operator phải chọn và ghi nhận thời điểm thu hồi credential cũ; **không mặc định để credential đã lộ còn hiệu lực tới sau flash**. Vì credential bị lộ, khuyến nghị thu hồi sớm. Nếu thu hồi trước khi firmware mới được nạp, ESP32 sẽ mất MQTT cho tới khi có firmware dùng credential mới. `SECURITY_HOLD` chỉ được gỡ sau khi operator xác nhận credential cũ đã bị thu hồi.
7. Kiểm tra Backend vẫn dùng principal riêng, đúng Fresh E2E database, `CommandDispatchEnabled=false`; xác nhận không có command activity. Chỉ sử dụng `SmartFarmMini_E2E_Fresh_20261126`.

## 4. Firmware readiness và build

- `config.h` Git-ignore: **PASS**.
- `TelemetryOnly=true`, TLS/8883 và CA hiện được ghi nhận từ lần review trước; tuy nhiên reviewer đã nạp toàn bộ ignored `config.h` vào bộ nhớ, trái yêu cầu không đọc password. Không có giá trị nào được xuất, nhưng bằng chứng đó có sai lệch quy trình; trạng thái các cờ này là **NOT RE-VERIFIED theo cách an toàn trong đợt này**.
- Source được rà soát xác nhận có certificate validation (`setCACert`) và đợi UTC/NTP hợp lệ trước TLS. Cần kiểm tra lại các cờ allowlisted bằng một truy vấn chỉ trích xuất đúng trường không nhạy cảm, không đọc/hiển thị dòng password, trước khi gỡ hold.
- PlatformIO Core 6.2.0 và môi trường `esp32dev` có sẵn: **PASS**.
- Build-only thử trong sandbox: **BLOCKED** trước bước compile vì `PermissionError` khi PlatformIO cố ghi lock/cache trong `C:\Users\Lenovo\.platformio` (`platforms.lock` và cache ownership). Không flash và không thay đổi firmware.
- Khả năng build sau khi thay credential: **NOT VERIFIED**. Cần chạy build trong môi trường PlatformIO được phép ghi cache sau khi operator cập nhật local config. Không yêu cầu hay thực hiện flash trong kế hoạch này.

## 5. Backend isolation

- GET `/health/ready` lúc `2026-11-26T09:35:41Z`: status Ready; database `SmartFarmMini_E2E_Fresh_20261126`; MQTT TLS/8883; Backend identity được nhận diện; telemetry topic filter đúng `FARM-ESP32-001`; GrantedQoS1; ACK subscription disabled; `commandDispatchEnabled=false`; device active/registered.
- Đây là kiểm tra HTTP read-only. Không kết nối MQTT harness, không publish message, không truy vấn SQL trực tiếp trong security review.
- `SmartFarmMiniDb` và các E2E database cũ không được truy cập.

## 6. Independent QA

- Exposure scan: **PASS** về kiểm tra không phát lại secret; không thấy khớp trong các báo cáo `.ai`. Các chuỗi khớp chung trong test files được phân loại là collision ở ngữ cảnh auth test, không phải bằng chứng MQTT credential.
- Backend isolation: **PASS** theo health endpoint; command dispatch false và DB pin đúng Fresh E2E.
- Firmware source safety: **PASS** cho Git-ignore và source TLS/NTP gates; cờ `TelemetryOnly`/TLS/port/CA cần safe targeted re-verification do sai lệch in-memory file read. Build mới sau rotation **NOT VERIFIED**.
- ACL: **NOT INDEPENDENTLY VERIFIED**; chỉ có khai báo/cấu hình operator cung cấp, không truy cập EMQX Console/API.
- Independent QA cần review lại kế hoạch này trước khi SECURITY_HOLD được gỡ. Review không được truy cập `config.h`, broker, database hoặc phần cứng.

## 7. Điều kiện gỡ SECURITY_HOLD

Chỉ chuyển khỏi hold cho kiểm thử MQTT/firmware khi tất cả điều kiện sau đạt:

1. Operator đã chọn thời điểm rotation và xác nhận credential cũ bị lộ đã bị thu hồi; secret mới được tạo/lưu riêng. Chỉ xác nhận trạng thái, không gửi giá trị secret.
2. ACL principal ESP32 được operator xác nhận chỉ Publish exact telemetry topic; backend giữ principal riêng.
3. Local config được cập nhật an toàn, vẫn Git-ignore; secret scan mới chỉ báo file path/count, không in dòng hoặc giá trị. Firmware nonsecret flags được xác minh lại bằng allowlist extraction không chạm vào password line.
4. Build PlatformIO thành công với cấu hình mới, không upload.
5. Có phê duyệt riêng cho flash trước khi bất kỳ thao tác upload nào diễn ra.
6. Sau flash được phê duyệt: telemetry-only được xác minh, không có command/ACK subscription/publish, không actuator activity; Backend vẫn dispatch false và dùng đúng Fresh E2E DB.
7. Independent QA xác nhận các bằng chứng; không có credential trong source tracked, log, report hoặc chat output mới.

Cho tới lúc đó: giữ SECURITY_HOLD, không đổi credential/ACL, không chạy MQTT test, không publish, không flash, không bật relay/bơm, không commit/push/merge.
