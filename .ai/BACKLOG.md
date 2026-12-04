# Smart Farm Mini — Backlog hiện tại

**Cập nhật:** 04/12/2026
**Nhánh làm việc:** `feature/development-runtime-integration`
**Baseline:** `develop` tại `ff0aa959c5f0a90f992141301a180cbddb6ced66` (PR #59 đã merge trước đó; HEAD hiện tại cũng chứa UI/UX merge #60).

## Trạng thái đã xác minh

- **Development telemetry:** PASS. Backend chạy cổng 5205 trên `SmartFarmMiniDb`; sau migration, health Ready, EMQX TLS/8883 Connected, đúng telemetry topic/GrantedQoS1, telemetryReady=true. SQL nhận readings mới và thiết bị online.
- **Command configuration safety:** PASS sau hotfix 04/12/2026. Tạo command nằm trong `CommandQueue`; mặc định và Development launch profile đều false. Dispatch false và ACK subscription off được ghim trong Development launch profiles. Configuration tests xác minh DI, thiếu/sai cấu hình, legacy key, precedence và launch profile.
- **EF database migration:** PASS ngày 04/12/2026. Backup COPY_ONLY/CHECKSUM verify PASS; guarded adoption sáu migration đầu; EF áp dụng migration lease thứ bảy. Đúng bảy history rows, schema/expiry kiểm tra đạt, business fingerprints khớp ngay sau migration. Chi tiết trong `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`.
- **Regression:** Latest rerun 04/12: Backend thường 192 passed, 16 opt-in SQL tests skipped, 0 failed; Frontend 80/80 PASS, typecheck/build PASS. Opt-in full Backend run trước đó trên cùng application revision là 208/208 PASS, gồm SQL integration 16/16 trên disposable fixtures.
- **Login scene/authentication:** `/login` render và fresh Development login/logout/protected routes/re-login PASS qua Browser MCP ngày 04/12/2026. Xem `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`.
- **Database lineage:** Đã đối soát trên `SmartFarmMiniDb`; 14 user tables gồm history, đủ bảy migration IDs; model drift không phát hiện. Năm commands cũ vẫn Pending nhưng attempts=0, lease null và hết hạn theo expiry backfill.
- **SoilMoisture:** hỗ trợ phần mềm/calibration code có trong firmware, nhưng chưa có điểm ADC đo thực nghiệm trong đất; không phát phần trăm chưa hiệu chuẩn.
- **Điều khiển:** tạo command và dispatch đang tắt. Pump/relay control và automatic irrigation chưa sẵn sàng; không xem test giả lập là bằng chứng phần cứng.
- **An toàn credential:** operator xác nhận credential autofill từng lộ đã được đổi; đây là xác nhận operator, chưa được kiểm chứng độc lập với IdP. Credential ESP32 cũ được operator báo đã rotate/revoke; ACL chưa được kiểm chứng độc lập trong acceptance.

## Roadmap ưu tiên

| Ưu tiên | Hạng mục | Trạng thái | Điều kiện hoàn tất |
|---|---|---|---|
| P1 | Development command config binding | DONE — 04/12/2026 | DI bind `CommandQueue:CommandCreationEnabled`; mặc định false. Appsettings và cả hai Development launch profiles pin creation/dispatch false, ACK filter rỗng. Sau hotfix, normal launch health trả ba cờ an toàn false. |
| P2 | Hiệu chuẩn soil moisture vật lý | BLOCKED — cần số đo thật | Đo nhiều mẫu ADC khi khô và trong đất ẩm có kiểm soát; lưu calibration; kiểm tra 0–100, polarity và dashboard. Không dùng phép nhúng nước làm mốc đất. |
| P3 | Edge safety và manual irrigation | NO-GO | Xác minh firmware/relay/ACK/deduplication/expiry/fail-safe trên bench không nối tải nguy hiểm; commands Pending đã hết hạn; không cho dispatch nếu chưa review độc lập và có phê duyệt phần cứng. |
| P4 | Automatic irrigation | NOT STARTED | Chỉ sau soil calibration và edge-safety/manual control đã được chứng minh; cần hysteresis, timeout, sensor-loss, stale-data và dry-run tests. |
| P5 | Login end-to-end | DONE — 04/12/2026 | Browser MCP xác minh fresh login, session refresh, logout, 9 protected routes redirect và re-login trên normal Development. |

## Development acceptance update — 04/12/2026

- 14/14 Browser acceptance cases PASS; health flags, UI, SQL latest telemetry và command aggregates đã đối chiếu. Chi tiết từng test/evidence trong `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`.
- Lần opt-in gần nhất trên revision hiện tại: Backend 208/208 PASS gồm SQL 16/16 trên disposable fixtures; Frontend baseline 80/80/typecheck/build PASS.
- Re-run sau acceptance: Backend thường 192 passed / 16 SQL fixture tests skipped / 0 failed; Frontend 80/80, typecheck/build PASS. SQL fixtures không chạy lại do ràng buộc chỉ dùng SmartFarmMiniDb; lịch sử 16/16 PASS giữ nguyên.
- SQL test snapshot: 9,558 readings; 5 command lịch sử, Pending, attempts=0, lease trống. Không có command nào được tạo trong acceptance.
- Còn các follow-up P2: Device Detail empty state chưa lấy telemetry; `/commands` hiển thị Pending cũ là “Đang gửi...”; OAuth origin 403, scene font CORS, THREE.Clock deprecated. Actuator control vẫn NO-GO.

## Phạm vi an toàn hiện hành

Runtime hiện tại chỉ nhận telemetry: `CommandQueue:CommandCreationEnabled=false`, `Mqtt:CommandDispatchEnabled=false`, ACK subscription tắt. Normal launch profile pin ba cờ an toàn; absent/invalid settings cũng fail closed. Không gửi command, không chạy pump/relay, không flash firmware. Schema migration đã hoàn tất; không tự động lặp migration.

## Historical PR release gate — checkpoint trước acceptance cuối (04/12/2026)

Các trạng thái trong snapshot này là lịch sử trước khi hoàn thành Browser acceptance và operator xác nhận credential rotation. Trạng thái hiện hành được ghi ở “Development acceptance update”.

- **SQL integration regression:** PASS, 16/16 SQL tests trên hai disposable `SmartFarmLeaseIT_*` fixtures; full suite 208/208 passed. TRX được lưu trong `backend/SmartFarm.UnitTests/TestResults/` và không đưa vào Git.
- **Authentication tại checkpoint:** logout/protected routes chưa xác minh; đã hoàn tất PASS ở acceptance mới hơn.
- **Credential tại checkpoint:** khi đó chưa xác nhận; sau đó operator xác nhận credential autofill đã được đổi (chưa independently verified với IdP).
- **Git tại checkpoint:** hotfix commit có mặt và branch sáu commit ahead; phần publish đang được thực hiện theo nhiệm vụ publication mới.
