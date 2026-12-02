# Smart Farm Mini — Post-Remediation Runtime E2E Report

**Ngày:** 27/11/2026  
**Branch:** `feature/iot-end-to-end-integration`  
**Fresh E2E DB được phép:** `SmartFarmMini_E2E_Fresh_20261126`  
**DeviceCode:** `FARM-ESP32-001`

## Tóm tắt trạng thái

**Actual runtime E2E: BLOCKED.** Cổng Backend 5206 và Frontend 5173 không có listener. Không khởi động service, không kết nối MQTT và không dùng Browser MCP. Backend launcher duy nhất hiện có pin database E2E cũ; không an toàn để dùng cho Fresh DB.

**Automated source regression: PASS.** Backend 187 passed, Frontend 41/41, typecheck/build PASS. Những kết quả này không thay thế runtime Browser E2E.

## Phase 1 — Backend preflight

### Process, port và launcher

| Kiểm tra | Kết quả |
|---|---|
| Listener trên 5206 | Không có |
| Listener trên 5173 | Không có |
| `GET http://127.0.0.1:5206/health/ready` | Không phản hồi; Backend đang dừng |
| Branch hiện tại | `feature/iot-end-to-end-integration` |
| Fresh E2E Backend launcher | Không tìm thấy |

`.ai/Start_ESP32_Backend_E2E.ps1` **không được sử dụng**: script pin `SmartFarmMini_E2E_20261125_9C4A` (DB cũ) và chỉ đặt `Mqtt__CommandDispatchEnabled=false`; không đặt `Mqtt__CommandCreationEnabled=false`. Không được dùng script đó cho lượt này.

### Fresh database và Pending command — chỉ đọc

Đã kết nối LocalDB bằng Windows host với query có `DB_NAME()` guard, chỉ SELECT trên đúng Fresh E2E database:

- SQL Server: `LAPTOP-UKV16E8V\LOCALDB#E26C75D0`
- `DB_NAME()`: `SmartFarmMini_E2E_Fresh_20261126`
- `FARM-ESP32-001`: một lệnh `START_PUMP` ở trạng thái `Pending` (Status 1), số lượng 1.
- Lệnh đã hết hạn: tạo `2026-11-26 09:50:50.3103406 +00:00`, hết hạn `2026-11-26 10:00:50.3103406 +00:00`; `DispatchAttemptCount=0`.
- Không đọc payload; không thay đổi record.

Snapshot khớp với bằng chứng đã ghi trong [HIL QA report](SMARTFARM_HIL_E2E_QA_REPORT.md) ngày 27/11: một lệnh operator tạo, hết hạn, chưa có bằng chứng publish, attempt bằng 0. Vì không khởi động Backend hoặc gửi command trong lượt này, không có hành động của lượt kiểm thử làm thay đổi command. Không thể xác nhận health flag runtime hiện tại khi Backend đang dừng.

## Phase 2 — Frontend preflight

Đã rà [launcher Frontend](Start_Fresh_E2E_Frontend.ps1), parser PowerShell PASS. Các cấu hình được đặt trong process Vite, không sửa `.env.local`:

- `VITE_API_BASE_URL=http://127.0.0.1:5206`
- `VITE_E2E_MODE=true`
- `VITE_CONTROL_DISABLED=true`

Trước khi chạy Vite, launcher yêu cầu `/health/ready` khớp database Fresh E2E, MQTT Connected, `telemetryReady=true`, đúng device/topic, ACK subscription disabled, `commandCreationEnabled=false`, `commandDispatchEnabled=false` và cổng 5173 còn trống. Resolver API fail-fast trong E2E nếu thiếu URL tường minh.

Đã chạy launcher để kiểm tra fail-closed khi Backend dừng: health preflight thất bại và Vite không khởi động. Frontend runtime vì vậy chưa có để kiểm tra URL API qua Network.

## Phase 3 — Browser E2E

**BLOCKED / NOT RUN.** Không có Frontend/Backend listener để kiểm thử. Chrome bridge trước đó báo native pipe không khả dụng và browser-client không được trust; không dùng phương thức khác để vượt ranh giới này.

Do đó các nội dung sau chưa được xác minh trên runtime hiện tại: login, thiết bị hiển thị, controls không actionable, SignalR Connected/transport, timestamp sau refresh, cảnh báo offline theo thiết bị, WaterLevel nhị phân, sensor chưa tích hợp, realtime update và persistence sau reload. Source-level tests cho giao diện đã pass, nhưng không phải Browser E2E.

## Phase 4 — Command safety

- Source/controller/middleware tests xác nhận command bị từ chối HTTP 409 `DEVICE_COMMANDS_DISABLED` trước khi repository ghi dữ liệu.
- Backend unit suite PASS: 187 tests. Lệnh thực tế trong DB là bằng chứng cũ operator tạo; lượt này chỉ SELECT và không gửi request tạo command.
- Runtime `/health/ready` flags chưa xác minh được do Backend dừng. Không publish MQTT, không thay đổi Pending record, không bật actuator.

## Phase 5 — Regression

| Kiểm thử | Kết quả |
|---|---|
| Backend tests | **PASS:** 187 passed, 0 failed, 16 skipped / 203 total. SQL suites opt-in được tắt; không tạo hoặc migrate database. TRX: `.ai/test-results/post-remediation-runtime-trx/post-remediation-backend.trx`. |
| Frontend tests | **PASS:** 41/41, 13 files. |
| Typecheck | **PASS** |
| Frontend build | **PASS**, bundle JS 600.81 kB raw / 167.94 kB gzip; vẫn có cảnh báo Vite >500 kB. |
| SQL integration | **NOT RUN**; tránh tạo fixture/DB mới và không chạy migration. |
| Browser MCP | **BLOCKED**; Chrome trust bridge unavailable và app không chạy. |
| Runtime logs | **NOT AVAILABLE**; không có Backend/Frontend process. |

Không có token/password được in. Không có source production thay đổi trong task này.

## Blocker và yêu cầu để tiếp tục

1. Cần một Backend E2E launcher/procedure được xác nhận là pin duy nhất vào `SmartFarmMini_E2E_Fresh_20261126`, nạp secret không in ra, đặt cả `CommandCreationEnabled=false` và `CommandDispatchEnabled=false`, đúng telemetry topic và ACK subscription disabled. Launcher hiện có không đáp ứng các điều kiện đó.
2. Cần operator phê duyệt việc khởi chạy Backend E2E đã pin an toàn vào 5206; lúc này mới có thể kiểm tra `/health/ready` và chạy Frontend launcher.
3. Sau khi service chạy, cần Chrome bridge được trust/khả dụng hoặc operator cung cấp bằng chứng Chrome thủ công (ảnh và Network/Console đã che token) cho các tiêu chí Phase 3.

## Verdict

- **Regression source:** PASS.
- **Fresh DB identity read-only:** PASS.
- **Pending command unchanged by this test:** PASS; chỉ SELECT, snapshot trùng bằng chứng trước đó.
- **Backend runtime flags / Frontend runtime target:** BLOCKED.
- **Browser E2E:** BLOCKED.
- **Telemetry-only demo:** **CONDITIONAL GO** sau khi Backend launcher/preflight được duyệt và runtime Browser smoke hoàn tất.
- **Pump/relay control:** **NO-GO**.
