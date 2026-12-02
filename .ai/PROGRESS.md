# Smart Farm Mini — Tiến độ dự án

**Cập nhật:** 02/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration` từ `develop` HEAD `ff0aa959c5f0a90f992141301a180cbddb6ced66`. Các thay đổi cũ được giữ nguyên và nội dung đã tách thành các commit local; chưa push.

## Runtime Development

| Hạng mục | Trạng thái | Bằng chứng |
|---|---|---|
| Backend normal Development | PASS | Restart bằng `dotnet run --project ... --launch-profile http`; `/health/ready`: DB `SmartFarmMiniDb` Ready, EMQX TLS/8883 Connected, telemetry topic đúng, `GrantedQoS1`, telemetryReady=true, command creation/dispatch=false, ACK filter disabled. |
| MQTT → Backend → SQL | PASS | Sau khi topic override cũ bị gỡ khỏi User Secrets, `FARM-ESP32-001` chuyển offline→online; reading count tăng 3.613→3.637, các mẫu gần nhất là 24,4°C, 74,6%, WaterLevel 100%. Backend restart sau đó reconnect và tiếp tục nhận telemetry. |
| Frontend normal Development | PASS | Vite từ `frontend/smartfarm-web`, 5173; `/`, `/login`, `/dashboard` trả SPA HTML; Browser Network cho thấy REST gọi `localhost:5205` và trả 200. `.env.local` không bị sửa. |
| Dashboard / SignalR | PASS | Browser MCP hiển thị MQTT/SignalR Connected; sensor cards và timestamp; F5 giữ giá trị đã lưu. Sau restart, SignalR negotiate thành công và UI Connected. |
| Fresh login | BLOCKED | `/login` render đúng. Submit bằng dữ liệu autofill hiện có trả 401; không thử lại và không tạo/reset tài khoản. Cần tài khoản Development test được xác nhận. |

## Regression

- Backend: **188 passed, 16 skipped, 0 failed**. Nhóm SQL lease opt-in bị skip; không chạy trên DB thật.
- Frontend: **80 passed**; typecheck và production build PASS.
- `git diff --check` và JSON cấu hình PASS.
- Browser console: các negotiate 401 đầu tiên hết sau refresh-token và negotiate 200; vẫn còn warning CORS font trong iframe cảnh 3D và Google OAuth 403 do origin chưa được cấp phép.

## Database / migration

`SmartFarmMiniDb` ONLINE, 13 bảng, device telemetry active. `dbo.__EFMigrationsHistory` thiếu. Đã kiểm tra read-only: 6 migration effects có trong schema, nhưng initial migration không thể replay vì bảng đã tồn tại; migration thứ bảy `AddDeviceCommandDispatchLeases` còn thiếu 4 cột và index. Năm DeviceCommands giữ nguyên aggregate `Status=1`. Không chạy migration, backup, restore, DDL/DML hoặc thay đổi command trong lượt này.

Sau lần restart cuối sau unit tests, SELECT-only ghi nhận 4.147 readings và thiết bị online tại `2026-12-02T15:28:35Z`; SELECT-only sensor snapshot lúc 15:28Z là 28.4°C, 73.5%, WaterLevel 100%; MQTT/SignalR Connected. Năm command records vẫn không đổi.

Chi tiết classification và rehearsal sequence nằm trong `.ai/SMARTFARM_DATABASE_RECONCILIATION_PLAN.md`.

## Login hotfix và credential finding

Scene fallback/error boundary có automated tests; Browser MCP xác nhận `/login` render form và scene frame mà không có màn trắng. Đây chưa phải bằng chứng đăng nhập thành công. Trong một snapshot chẩn đoán, Browser MCP đưa credential autofill test vào tool output; giá trị không được lưu trong repository/báo cáo hoặc lặp lại. Vì credential có thể được dùng ở môi trường khác, xoay vòng nếu còn hoạt động. Không ghi secret trong tài liệu.

## Tiếp theo

1. Xác minh fresh login bằng một Development test account hợp lệ, không chia sẻ password qua chat.
2. Xin phê duyệt riêng trước khi tạo backup/clone; thực hiện migration rehearsal trên bản clone mới, không trên SmartFarmMiniDb.
3. Thu ADC khô/ẩm trong đất và xác minh calibrated SoilMoisture.
4. Chỉ sau edge-safety bench review mới xem xét manual irrigation; automatic irrigation là hạng mục sau đó.

Pump/relay control vẫn disabled; automatic irrigation chưa hoạt động. Không có hardware action hay MQTT command nào được thực hiện.
