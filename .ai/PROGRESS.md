# Smart Farm Mini — Tiến độ dự án

**Cập nhật:** 04/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration` từ `develop` HEAD `ff0aa959c5f0a90f992141301a180cbddb6ced66`. Các thay đổi cũ được giữ nguyên và nội dung đã tách thành các commit local; chưa push.

## Runtime Development

| Hạng mục | Trạng thái | Bằng chứng |
|---|---|---|
| Backend normal Development | PASS | Restart sau migration trên 5205; `/health/ready`: `SmartFarmMiniDb` Ready, EMQX TLS/8883 Connected, đúng topic/`GrantedQoS1`, telemetryReady=true, command creation/dispatch=false, ACK subscription=false. Cờ tạo command được ép qua `CommandQueue__CommandCreationEnabled=false` vì key trong appsettings đang nằm sai section. |
| MQTT → Backend → SQL | PASS | Sau restart, SQL tăng 8.460→8.511 readings; FARM-ESP32-001 online, mẫu mới gồm 24,6°C, 72,7%, WaterLevel 100%. Commands giữ nguyên 5 Pending, attempts=0, lease rỗng và hết hạn. |
| Frontend normal Development | PASS (HTTP smoke) | Vite đang chạy 5173; GET `/` và `/dashboard` trả 200 với SPA HTML. Không sửa `.env.local`. |
| Dashboard / SignalR sau migration | NOT VERIFIED | Chrome bridge không kết nối được; không dùng công cụ khác để vượt giới hạn. Trạng thái Browser MCP trước migration được giữ làm bằng chứng lịch sử, không tính là hậu kiểm mới. |
| Fresh login | BLOCKED | `/login` render đúng. Submit bằng dữ liệu autofill hiện có trả 401; không thử lại và không tạo/reset tài khoản. Cần tài khoản Development test được xác nhận. |

## Regression

- Backend: **188 passed, 16 skipped, 0 failed**. Nhóm SQL lease opt-in bị skip; không chạy trên DB thật.
- Frontend: **80 passed**; typecheck và production build PASS.
- `git diff --check` và JSON cấu hình PASS.
- Browser console: các negotiate 401 đầu tiên hết sau refresh-token và negotiate 200; vẫn còn warning CORS font trong iframe cảnh 3D và Google OAuth 403 do origin chưa được cấp phép.

## Database / migration

**Live migration hoàn tất 04/12/2026:** backup COPY_ONLY/CHECKSUM verify PASS; guarded adoption tạo sáu history rows; EF áp dụng duy nhất `20261125012849_AddDeviceCommandDispatchLeases`. Database có 14 user tables, đúng 7 history records, đủ 4 lease/expiry columns và `IX_DevCmds_DispatchLease`; fingerprints nghiệp vụ khớp ngay sau migration. Năm DeviceCommands vẫn Pending, không bị sửa status/payload; đều hết hạn sau backfill. Chi tiết ở `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`.

Ngày 03/12/2026 đã hoàn tất rehearsal riêng: backup `COPY_ONLY/CHECKSUM` được verify; clone `SmartFarmMini_Reconcile_20261203_15a5c6af` có sáu history rows adopted bằng guarded clone-specific procedure và migration #7 chạy qua EF; clean bootstrap `SmartFarmMini_CleanBootstrap_20261203_259acd65` được khởi tạo bằng cả bảy migrations. Clone và clean schema có cùng normalized fingerprint; năm command clone vẫn Pending nhưng đã hết hạn theo backfill `CreatedAtUtc + 10m`. SQL integration: 16/16 PASS trên fixtures riêng. Các clone/test DB và backup được giữ nguyên.

Chi tiết backup, schema differences, QA và live deployment blockers nằm trong `.ai/SMARTFARM_DATABASE_REHEARSAL_REPORT.md`.

## Login hotfix và credential finding

Scene fallback/error boundary có automated tests; Browser MCP xác nhận `/login` render form và scene frame mà không có màn trắng. Đây chưa phải bằng chứng đăng nhập thành công. Trong một snapshot chẩn đoán, Browser MCP đưa credential autofill test vào tool output; giá trị không được lưu trong repository/báo cáo hoặc lặp lại. Vì credential có thể được dùng ở môi trường khác, xoay vòng nếu còn hoạt động. Không ghi secret trong tài liệu.

## Tiếp theo

1. Xác minh fresh login bằng một Development test account hợp lệ, không chia sẻ password qua chat.
2. Sửa cấu hình Development để `CommandQueue:CommandCreationEnabled=false` nằm đúng section và được áp dụng khi chạy bình thường, không phụ thuộc process environment override.
3. Xác minh fresh login/Dashboard khi Chrome bridge hoạt động và có tài khoản Development hợp lệ.
4. Thu ADC khô/ẩm trong đất và xác minh calibrated SoilMoisture.
5. Chỉ sau edge-safety bench review mới xem xét manual irrigation; automatic irrigation là hạng mục sau đó.

Pump/relay control vẫn disabled; automatic irrigation chưa hoạt động. Không có hardware action hay MQTT command nào được thực hiện.
