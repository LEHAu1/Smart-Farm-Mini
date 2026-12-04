# Smart Farm Mini — Backlog hiện tại

**Cập nhật:** 05/12/2026
**Nhánh làm việc:** `feature/sensor-analytics-alerts`
**Baseline:** `develop` tại `4e6dc7c756c0a7387a5304eb41c8870b47bee5be` (PR #62 đã merge).

## Sprint 4 — backlog cập nhật

| Ưu tiên | Hạng mục | Trạng thái | Điều kiện tiếp theo |
|---|---|---|---|
| P1 | Sensor analytics + hourly aggregation | IMPLEMENTED; live worker OFF | Backend + 20 SQL integration tests 250/250 PASS; clone runtime ran 90/90 bounded batches, 63 aggregate buckets matched raw SQL, restart idempotent. Browser acceptance BLOCKED; live backfill requires explicit approval. |
| P1 | Telemetry-driven alerts | IMPLEMENTED; live worker OFF | Migration 8 rehearsal PASS on clone; live preflight duplicate unresolved groups=0. Clone worker emitted four fixture-derived historical alerts, not physical incidents. Live migration/activation requires explicit approval. Summary/list filters synced; Alerts QA 9/9, Frontend 115/115 PASS. |
| P2 | Browser acceptance cho Sensors/Alerts | BLOCKED | Chrome bridge báo `browser-client is not trusted`; dùng quy trình trust được hỗ trợ, không bypass. |
| P2 | SoilMoisture physical calibration | DEFERRED | Thu thập ADC khô/ẩm thật và phê duyệt điểm hiệu chuẩn; chưa hiển thị % khi chưa hiệu chuẩn. |
| P3 | Manual/automatic irrigation | NO-GO | Giữ command creation/dispatch, ACK và actuator disabled đến khi edge safety được kiểm chứng riêng. |

## Sprint 3A runtime recovery — cập nhật 04/12/2026

- Windows/LocalDB read-only verification: **PASS**; target là `SmartFarmMiniDb`, bảy migration IDs hiện diện. Không migration hoặc ghi dữ liệu.
- Backend tests: **192 passed, 16 opt-in SQL tests skipped, 0 failed** (`--no-build --no-restore`). Build attempt riêng bị file lock do WebAPI đang chạy; không dừng service.
- Frontend latest Sprint 3A: **100/100 PASS**, Device Detail focused tests **11/11 PASS**, typecheck/build PASS. Historical full backend run: 208/208 PASS.
- Backend/frontend runtime health: **PASS**; DB Ready, MQTT Connected, telemetry SUBACK `GrantedQoS1`, telemetryReady=true, creation/dispatch/ACK subscription disabled. Cổng 5205 và 5173 đã được kiểm tra.
- Device Detail, command history, live telemetry, SignalR và refresh: **PASS** theo Browser MCP/runtime evidence trong phiên; ESP32 reconnect do operator xác nhận, dữ liệu mới được đối chiếu với SQL/API. Năm command hết hạn vẫn nguyên trạng, không có publish.
- Fresh login: operator-confirmed trong tab mới. Logout/protected-route acceptance 14/14 trước đó vẫn là bằng chứng gần nhất; lần thử lặp trong phiên bị Chrome trust bridge chặn.
- **Sprint 3A software-only: READY_FOR_PR.** Soil calibration vật lý vẫn **DEFERRED** do chưa thể lấy mẫu; Monitoring MVP tổng thể chưa hoàn tất. Pump/relay/automatic irrigation vẫn **NO-GO**.
- Rủi ro credential MQTT từng lộ vẫn được ghi nhận; operator báo đã rotate/revoke, chưa xác minh độc lập với broker/IdP.

## Trạng thái đã xác minh

- **Development telemetry:** PASS. Backend chạy cổng 5205 trên `SmartFarmMiniDb`; sau migration, health Ready, EMQX TLS/8883 Connected, đúng telemetry topic/GrantedQoS1, telemetryReady=true. SQL nhận readings mới và thiết bị online.
- **Command configuration safety:** PASS sau hotfix 04/12/2026. Tạo command nằm trong `CommandQueue`; mặc định và Development launch profile đều false. Dispatch false và ACK subscription off được ghim trong Development launch profiles. Configuration tests xác minh DI, thiếu/sai cấu hình, legacy key, precedence và launch profile.
- **EF database migration:** PASS ngày 04/12/2026. Backup COPY_ONLY/CHECKSUM verify PASS; guarded adoption sáu migration đầu; EF áp dụng migration lease thứ bảy. Đúng bảy history rows, schema/expiry kiểm tra đạt, business fingerprints khớp ngay sau migration. Chi tiết trong `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`.
- **Regression:** Latest Sprint 3A: Backend no-build 192 passed, 16 opt-in SQL tests skipped, 0 failed; Frontend 100/100 PASS, typecheck/build PASS. Historical opt-in full Backend run 208/208 PASS, gồm SQL integration 16/16 trên disposable fixtures.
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
- Historical opt-in Backend run: 208/208 PASS gồm SQL 16/16 trên disposable fixtures; Frontend baseline trước Sprint 3A là 80/80/typecheck/build PASS.
- Latest Sprint 3A: Backend no-build 192 passed / 16 SQL fixture tests skipped / 0 failed; Frontend 100/100, typecheck/build PASS. SQL fixture tests không chạy lại trong Sprint 3A.
- SQL test snapshot: 9,558 readings; 5 command lịch sử, Pending, attempts=0, lease trống. Không có command nào được tạo trong acceptance.
- Follow-up mới nhất: Device Detail và nhãn Pending/expired đã được sửa trong Sprint 3; xem phần cập nhật cuối tài liệu. OAuth origin 403, scene font CORS và THREE.Clock deprecation vẫn là technical debt. Actuator control vẫn NO-GO.

## Phạm vi an toàn hiện hành

Runtime hiện tại chỉ nhận telemetry: `CommandQueue:CommandCreationEnabled=false`, `Mqtt:CommandDispatchEnabled=false`, ACK subscription tắt. Normal launch profile pin ba cờ an toàn; absent/invalid settings cũng fail closed. Không gửi command, không chạy pump/relay, không flash firmware. Schema migration đã hoàn tất; không tự động lặp migration.

## Historical PR release gate — checkpoint trước acceptance cuối (04/12/2026)

Các trạng thái trong snapshot này là lịch sử trước khi hoàn thành Browser acceptance và operator xác nhận credential rotation. Trạng thái hiện hành được ghi ở “Development acceptance update”.

- **SQL integration regression:** PASS, 16/16 SQL tests trên hai disposable `SmartFarmLeaseIT_*` fixtures; full suite 208/208 passed. TRX được lưu trong `backend/SmartFarm.UnitTests/TestResults/` và không đưa vào Git.
- **Authentication tại checkpoint:** logout/protected routes chưa xác minh; đã hoàn tất PASS ở acceptance mới hơn.
- **Credential tại checkpoint:** khi đó chưa xác nhận; sau đó operator xác nhận credential autofill đã được đổi (chưa independently verified với IdP).
- **Git tại checkpoint:** hotfix commit có mặt và branch sáu commit ahead; phần publish đang được thực hiện theo nhiệm vụ publication mới.

## Historical Sprint 3 checkpoint before runtime recovery — 04/12/2026 (superseded)

- **Device Detail:** code/tests PASS (10 tests). Fetch latest theo device thuộc owner, lọc event realtime theo device ID, hiển thị các cảm biến được hỗ trợ cùng online/offline, timestamp và stale/empty/error state. Browser/API/SQL runtime đối chiếu: BLOCKED — Browser MCP bridge không được trust và LocalDB không truy cập được từ môi trường này.
- **Command history:** code/tests PASS; Pending còn hạn là `Chờ xử lý`, Pending có expiry với `now >= ExpiresAtUtc` là `Đã hết hạn`. Không tạo trạng thái `Đang gửi` từ attempt count/lease; ACK và Completed giữ ý nghĩa riêng. Không sửa dữ liệu command đã lưu.
- **Backend sensor contract:** SoilMoisture đã được hỗ trợ end-to-end trong source; không thêm migration hay thay đổi backend.
- **Firmware software:** build-only PASS; RAM 47,088 bytes (14.4%), Flash 913,885 bytes (69.7%). Khi calibration không hợp lệ chỉ log raw ADC, không gửi phần trăm giả. Không flash thiết bị.
- **Physical soil calibration:** BLOCKED — operator chưa thể lấy mẫu; cần ít nhất 30 mẫu ADC ổn định trong đất khô và 30 mẫu trong đất ẩm có kiểm soát, cùng đầu dò/độ sâu/loại đất gần tương đương. Không nhúng nước.
- **Regression:** frontend 99/99, typecheck/build PASS; backend source không đổi, prior suite 208/208 giữ nguyên baseline. Re-run backend trong môi trường hiện tại bị VSTest/build process dừng không có kết quả test; không được tính là PASS mới.
- **Browser acceptance:** BLOCKED; kết nối Browser MCP trả “browser-client is not trusted”. Không bypass trust boundary.

ACTUATOR_CONTROL remains **NO-GO**. Soil calibration endpoints and telemetry E2E remain unverified until real samples are collected and approved.
