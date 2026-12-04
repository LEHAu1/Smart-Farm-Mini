# Smart Farm Mini — Backlog hiện tại

**Cập nhật:** 04/12/2026
**Nhánh làm việc:** `feature/development-runtime-integration`
**Baseline:** `develop` tại `ff0aa959c5f0a90f992141301a180cbddb6ced66` (PR #59 đã merge trước đó; HEAD hiện tại cũng chứa UI/UX merge #60).

## Trạng thái đã xác minh

- **Development telemetry:** PASS. Backend chạy cổng 5205 trên `SmartFarmMiniDb`; sau migration, health Ready, EMQX TLS/8883 Connected, đúng telemetry topic/GrantedQoS1, telemetryReady=true. SQL nhận readings mới và thiết bị online.
- **Command configuration safety:** PASS sau hotfix 04/12/2026. Tạo command nằm trong `CommandQueue`; mặc định và Development launch profile đều false. Dispatch false và ACK subscription off được ghim trong Development launch profiles. Configuration tests xác minh DI, thiếu/sai cấu hình, legacy key, precedence và launch profile.
- **EF database migration:** PASS ngày 04/12/2026. Backup COPY_ONLY/CHECKSUM verify PASS; guarded adoption sáu migration đầu; EF áp dụng migration lease thứ bảy. Đúng bảy history rows, schema/expiry kiểm tra đạt, business fingerprints khớp ngay sau migration. Chi tiết trong `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`.
- **Frontend regression:** 80 tests PASS; typecheck/build PASS. **Backend regression:** 188 passed, 16 skipped, 0 failed; 16 SQL lease tests opt-in không chạy trong suite này.
- **Login scene hotfix:** trang `/login` render lại, scene/canvas có mặt, không còn trắng/crash trong Browser MCP. Fresh login chưa PASS: lần submit hiện có trả HTTP 401; cần tài khoản Development test hợp lệ để xác minh luồng thành công.
- **Database lineage:** Đã đối soát trên `SmartFarmMiniDb`; 14 user tables gồm history, đủ bảy migration IDs; model drift không phát hiện. Năm commands cũ vẫn Pending nhưng attempts=0, lease null và hết hạn theo expiry backfill.
- **SoilMoisture:** hỗ trợ phần mềm/calibration code có trong firmware, nhưng chưa có điểm ADC đo thực nghiệm trong đất; không phát phần trăm chưa hiệu chuẩn.
- **Điều khiển:** tạo command và dispatch đang tắt. Pump/relay control và automatic irrigation chưa sẵn sàng; không xem test giả lập là bằng chứng phần cứng.
- **An toàn credential:** Browser MCP từng đưa giá trị autofill của một tài khoản test vào tool output trong lúc chẩn đoán; lần đăng nhập đó trả 401. Không ghi lại giá trị. Xem credential đó là đã lộ và xoay vòng nếu còn sử dụng. Credential ESP32 từng lộ trước đó được operator báo đã revoke/rotate nhưng lượt này không xác minh ACL độc lập.

## Roadmap ưu tiên

| Ưu tiên | Hạng mục | Trạng thái | Điều kiện hoàn tất |
|---|---|---|---|
| P1 | Development command config binding | DONE — 04/12/2026 | DI bind `CommandQueue:CommandCreationEnabled`; mặc định false. Appsettings và cả hai Development launch profiles pin creation/dispatch false, ACK filter rỗng. Sau hotfix, normal launch health trả ba cờ an toàn false. |
| P2 | Hiệu chuẩn soil moisture vật lý | BLOCKED — cần số đo thật | Đo nhiều mẫu ADC khi khô và trong đất ẩm có kiểm soát; lưu calibration; kiểm tra 0–100, polarity và dashboard. Không dùng phép nhúng nước làm mốc đất. |
| P3 | Edge safety và manual irrigation | NO-GO | Xác minh firmware/relay/ACK/deduplication/expiry/fail-safe trên bench không nối tải nguy hiểm; commands Pending đã hết hạn; không cho dispatch nếu chưa review độc lập và có phê duyệt phần cứng. |
| P4 | Automatic irrigation | NOT STARTED | Chỉ sau soil calibration và edge-safety/manual control đã được chứng minh; cần hysteresis, timeout, sensor-loss, stale-data và dry-run tests. |
| P5 | Login end-to-end | BLOCKED | Dùng tài khoản Development test hợp lệ; kiểm tra fresh login → session → dashboard qua Browser MCP. Login sau migration chưa xác minh do Chrome bridge lỗi. |

## Phạm vi an toàn hiện hành

Runtime hiện tại chỉ nhận telemetry: `CommandQueue:CommandCreationEnabled=false`, `Mqtt:CommandDispatchEnabled=false`, ACK subscription tắt. Normal launch profile pin ba cờ an toàn; absent/invalid settings cũng fail closed. Không gửi command, không chạy pump/relay, không flash firmware. Schema migration đã hoàn tất; không tự động lặp migration.
