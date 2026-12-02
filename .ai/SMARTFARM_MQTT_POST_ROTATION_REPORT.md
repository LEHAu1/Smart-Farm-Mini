# Smart Farm Mini — Post-Rotation Security Verification

**Ngày:** 26/11/2026  
**Branch:** `feature/iot-end-to-end-integration`  
**Trạng thái:** `SECURITY_HOLD` — rotation chưa được operator xác nhận; không flash.

## Kết quả tóm tắt

| Hạng mục | Kết quả | Bằng chứng |
|---|---|---|
| Credential cũ đã revoke | **NOT VERIFIED** | Operator trả lời chưa/không xác nhận đã revoke. |
| ACL principal mới | **NOT VERIFIED** | Chưa có xác nhận hoặc bằng chứng ACL từ EMQX Console; không truy cập broker/admin API. |
| Config dùng principal mới | **FAIL / NOT READY** | Trích xuất allowlist không in giá trị cho thấy `NewPrincipalConfigured=false`. |
| `config.h` Git-ignore | **PASS** | `git check-ignore` xác nhận file bị ignore. |
| `TelemetryOnly=true` | **PASS** | Truy vấn allowlist chỉ trả boolean. |
| TLS / port 8883 / CA | **PASS** | TLS true, port 8883, CA block hiện diện và không khớp placeholder; chỉ kết quả boolean được in. |
| PlatformIO build | **BLOCKED / NOT RUN** | Cấu hình hiện không dùng principal mới; build có thể đóng gói credential cũ vào firmware binary. Không tạo binary. Lần build trước cũng bị sandbox chặn khi PlatformIO ghi cache trong user profile. |
| Backend isolation | **PASS** | Health GET lúc 09:43:37Z báo đúng Fresh E2E DB, Backend identity, TLS/8883, dispatch false, exact telemetry subscription GrantedQoS1, ACK subscription disabled. |
| Independent QA | **PENDING** | Đang chờ review chỉ đọc báo cáo này; reviewer không truy cập config, broker, DB hoặc hardware. |

Không có credential, token hoặc connection string trong báo cáo. Không tạo artifact firmware mới.

## 1. Exposure/rotation status

- Credential category bị ảnh hưởng: mật khẩu MQTT riêng của ESP32 principal `smartfarm_esp32_001`.
- Operator chưa xác nhận principal cũ đã revoke; do đó trạng thái revoke là **NOT VERIFIED**, không được giả định đã hoàn tất.
- Principal thay thế dự kiến: `smartfarm_esp32_001_v2`. Operator chưa xác nhận đã tạo principal hoặc cấu hình ACL.
- ACL hiện tại không được đọc từ EMQX. Mức quyền yêu cầu tối thiểu là Publish duy nhất vào `smartfarm/device/FARM-ESP32-001/telemetry`; không Subscribe, không publish command/ACK, không wildcard và không truy cập device topic khác.

## 2. Firmware nonsecret verification

Đã truy vấn riêng từng trường được allowlist, không dump `config.h` và không xuất dòng password:

- Git ignored: `true`.
- Configured principal matches expected new principal: `false`.
- TelemetryOnly: `true`.
- TLS enabled: `true`.
- MQTT port 8883: `true`.
- CA certificate block present: `true`; placeholder absent: `true`.

Vì principal mới chưa có trong config, không chạy build để tránh tạo binary có thể chứa credential cũ. Không có thay đổi config hoặc firmware.

## 3. Backend isolation

GET `/health/ready` lúc `2026-11-26T09:43:37Z` cho kết quả:

- Status Ready; database đúng `SmartFarmMini_E2E_Fresh_20261126`.
- Backend MQTT principal được nhận diện là Backend identity; tách biệt với ESP32 principal.
- TLS true, port 8883; topic filter đúng telemetry của `FARM-ESP32-001` và SUBACK GrantedQoS1.
- `commandDispatchEnabled=false`; ACK subscription disabled.

Đây là HTTP health check read-only. Không chạy MQTT harness, không publish MQTT, không truy cập SQL trực tiếp, không query `SmartFarmMiniDb` hoặc E2E database cũ.

## 4. Artifact/secret scan

- Báo cáo mới này chỉ ghi status, tên principal, topic và booleans đã lọc; không ghi giá trị secret.
- Exposure scan trước đó trên 457 tracked paths và 107 file text trong `.ai` không tìm thấy giá trị khớp trong báo cáo. Ba string collision trong test auth không liên quan MQTT, không phải bằng chứng credential bị commit.
- Lần kiểm tra hiện tại không tạo firmware binary, log build hoặc artifact mới có thể chứa secret.

## 5. Independent QA

**Trạng thái: PENDING.** QA được yêu cầu chỉ review report, không đọc `config.h`, không kết nối EMQX, không truy cập database hoặc hardware. Kết quả QA sẽ được cập nhật sau khi nhận review.

## 6. Các bước cần operator hoàn tất

1. Tạo/thay credential ESP32 bằng principal mới và xác nhận đã revoke principal cũ; chỉ báo trạng thái, không gửi password/token.
2. Xác nhận ACL trên EMQX: principal mới chỉ Publish exact telemetry topic nêu trên; lưu bằng chứng đã che secret.
3. Cập nhật ignored `config.h` an toàn để principal khớp `smartfarm_esp32_001_v2`; không chạy lệnh hoặc chụp màn hình có password.
4. Sau khi config đúng, chạy PlatformIO build-only trong môi trường có quyền ghi cache. Trước đó không build vì binary có thể chứa credential cũ. Không upload.
5. Flash chỉ sau một phê duyệt riêng. Sau flash, kiểm tra telemetry-only bằng quy trình được duyệt; không gửi command/ACK hoặc tác động actuator.
6. Giữ `CommandDispatchEnabled=false`; Backend tiếp tục trỏ duy nhất tới Fresh E2E DB.

**Kết luận:** `SECURITY_HOLD` giữ nguyên. Chưa đủ bằng chứng về revoke, ACL mới hoặc config principal mới; build và flash chưa được phép/thực hiện trong trạng thái hiện tại.
