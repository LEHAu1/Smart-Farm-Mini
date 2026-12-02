# Smart Farm Mini — Backlog hiện tại

**Cập nhật:** 02/12/2026
**Nhánh làm việc:** `feature/development-runtime-integration`
**Baseline:** `develop` tại `ff0aa959c5f0a90f992141301a180cbddb6ced66` (PR #59 đã merge trước đó; HEAD hiện tại cũng chứa UI/UX merge #60).

## Trạng thái đã xác minh

- **Development telemetry:** PASS. Backend thông thường chạy cổng 5205, dùng `SmartFarmMiniDb`, EMQX TLS/8883, subscribe đúng topic thiết bị, đã nhận/lưu telemetry mới. Sau khi restart, health vẫn Ready và subscription `GrantedQoS1`; Dashboard/SignalR Connected.
- **Frontend regression:** 80 tests PASS; typecheck/build PASS. **Backend regression:** 188 passed, 16 skipped, 0 failed; 16 SQL lease tests opt-in không chạy trong suite này.
- **Login scene hotfix:** trang `/login` render lại, scene/canvas có mặt, không còn trắng/crash trong Browser MCP. Fresh login chưa PASS: lần submit hiện có trả HTTP 401; cần tài khoản Development test hợp lệ để xác minh luồng thành công.
- **Database lineage:** `SmartFarmMiniDb` có 13 bảng nhưng thiếu `dbo.__EFMigrationsHistory`. Sáu migration sau initial migration có schema effects được ghi nhận; initial migration xung đột nếu replay trên DB có sẵn; migration lease thứ bảy chưa có columns/index. Chưa chạy migration.
- **SoilMoisture:** hỗ trợ phần mềm/calibration code có trong firmware, nhưng chưa có điểm ADC đo thực nghiệm trong đất; không phát phần trăm chưa hiệu chuẩn.
- **Điều khiển:** tạo command và dispatch đang tắt. Pump/relay control và automatic irrigation chưa sẵn sàng; không xem test giả lập là bằng chứng phần cứng.
- **An toàn credential:** Browser MCP từng đưa giá trị autofill của một tài khoản test vào tool output trong lúc chẩn đoán; lần đăng nhập đó trả 401. Không ghi lại giá trị. Xem credential đó là đã lộ và xoay vòng nếu còn sử dụng. Credential ESP32 từng lộ trước đó được operator báo đã revoke/rotate nhưng lượt này không xác minh ACL độc lập.

## Roadmap ưu tiên

| Ưu tiên | Hạng mục | Trạng thái | Điều kiện hoàn tất |
|---|---|---|---|
| P1 | EF migration reconciliation | BLOCKED — chưa rehearsal migration lease thứ 7 trên clone mới | Đối chiếu đủ lineage, tạo/restore clone sau phê duyệt, thử adoption 6 migration đã có hiệu ứng và migration lease, kiểm tra schema/data/commands, QA độc lập. Không ghi SmartFarmMiniDb. |
| P2 | Hiệu chuẩn soil moisture vật lý | BLOCKED — cần số đo thật | Đo nhiều mẫu ADC khi khô và trong đất ẩm có kiểm soát; lưu calibration; kiểm tra 0–100, polarity và dashboard. Không dùng phép nhúng nước làm mốc đất. |
| P3 | Edge safety và manual irrigation | NO-GO | Xác minh firmware/relay/ACK/deduplication/expiry/fail-safe trên bench không nối tải nguy hiểm; xử lý queue và schema trước khi cho phép dispatch. Sau đó mới xin phê duyệt phần cứng. |
| P4 | Automatic irrigation | NOT STARTED | Chỉ sau soil calibration và edge-safety/manual control đã được chứng minh; cần hysteresis, timeout, sensor-loss, stale-data và dry-run tests. |
| P5 | Login end-to-end | BLOCKED | Dùng tài khoản Development test hợp lệ qua quy trình được phê duyệt; chứng minh login mới → session → dashboard, không dựa vào browser session cũ. |

## Phạm vi an toàn hiện hành

Chỉ nhận telemetry trong Development; `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`, ACK subscription tắt. Không gửi command, không chạy pump/relay, không flash firmware. Không tự động chạy migration hoặc ghi migration history.