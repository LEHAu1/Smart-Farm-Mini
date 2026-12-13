# Smart Farm Mini — Backlog hiện tại

## Phase 5 final acceptance — 08/12/2026

- [x] Screen Capture upload software implementation, owner-scoped HTTP checks, JPEG validation/cleanup and automated regressions.
- [x] Disposable migration clone rehearsal through migration 12; no live database changes.
- [x] Isolated HTTP E2E for valid/invalid/oversized/unauthorized/cross-owner/disabled-camera paths.
- [ ] Browser MCP acceptance: native picker, live preview, manual capture, gallery/reload persistence and track cleanup remain unverified. Current attempt blocked by bridge timeouts; an earlier attempt from 5292 failed CORS, then correct origin 5173 was tried.
- [ ] Independent QA execution of migration 8→12 clone/DBCC remains blocked; source review is complete.
- [ ] Render updated academic DOCX and regenerate its PDF with Word/LibreOffice; DOCX text is updated but page layout is unverified. Fill school/student placeholders from official details. Current Phase 5 acceptance report PDF and presentation PDF are refreshed.
- [ ] Obtain separate approval before any migration on SmartFarmMiniDb.
- [ ] Physical ESP32-CAM remains deferred; no flash/boot/snapshot evidence. Soil calibration still requires measured dry/wet samples.
- ACTUATOR_CONTROL: **NO-GO**. MQTT command/dispatch/ACK remain disabled.

---


## Cập nhật camera demo — Phase 5 final status (08/12/2026)

- Screen Capture HTTP E2E PASS trên runtime disposable: upload, gallery/image retrieval, owner isolation, validation và cleanup sau lỗi DB. Browser native picker/preview/capture UI/gallery reload/track cleanup vẫn **BLOCKED** do Browser MCP timeout.
- Migration #8–#12 rehearsal **PASS** trên restored disposable clone; independent LocalDB/DBCC rerun **BLOCKED**; không áp dụng migration lên `SmartFarmMiniDb`.
- Physical ESP32-CAM: **DEFERRED / NOT VERIFIED**; không flash, không boot/stream evidence. Soil calibration vẫn cần mẫu ADC đất khô/ẩm thật.
- ACTUATOR_CONTROL: **NO-GO**; command creation/dispatch/ACK vẫn disabled.

**Cập nhật:** 05/12/2026
**Nhánh làm việc:** `feature/camera-monitoring`
**Baseline:** `develop` tại `f746c060fb6959928c0d2f09130ff94d5ac16d57` (PR #63 đã merge).

## Khảo sát ban đầu — Camera monitoring

- **Hiện trạng source:** `firmware/esp32-camera/` hiện chỉ có README mô tả ESP32-CAM AI-Thinker, OV2640 và ý tưởng time-lapse/MJPEG; chưa có firmware source/config/build target trong thư mục này.
- **Backend/frontend:** không tìm thấy camera capture, stream, storage hay API integration trong backend. Trang Devices chỉ ghi OV2640 “Chờ tích hợp phần cứng”; đây là nhãn giao diện, không phải bằng chứng camera đã kết nối.
- **Trạng thái:** NOT IMPLEMENTED / hardware NOT VERIFIED. Chưa có camera runtime hoặc dashboard stream để kiểm thử.
- **Việc cần làm trước triển khai:** xác nhận model board/camera và cách kết nối mạng; chọn snapshot hay MJPEG/WebRTC; thiết kế xác thực/ủy quyền, giới hạn truy cập stream, lưu trữ/retention và xử lý mất kết nối; sau đó lập firmware/API/UI slices cùng test fixture. Không giả định module camera đang có mặt hoặc hoạt động.

## Trạng thái Sprint 4 mới nhất — 05/12/2026

> Closure snapshot bên dưới là hiện hành. Runtime worker restart, post-restart SQL verification và targeted Browser acceptance đã hoàn tất. Xem `.ai/SMARTFARM_SPRINT4_LIVE_ACTIVATION_REPORT.md`.

- **Runtime monitoring:** PASS trên Development sau start `http-monitoring`; health báo workers Enabled, DB Ready, MQTT Connected/GrantedQoS1, telemetryReady=true. Command creation/dispatch và ACK subscription vẫn disabled.
- **Aggregation/alerts:** PASS — 87/87 expected aggregate buckets khớp raw SQL trong 90 ngày, không missing/orphan/mismatch hoặc duplicate key. Alert offline thoáng qua khi backend dừng đã tự resolve sau telemetry recovery; alert của device 003 vẫn unresolved.
- **Telemetry/safety:** FARM-ESP32-001 online và dữ liệu mới được lưu. Năm command lịch sử không thay đổi, attempts 0, lease trống; không có command/ACK/hardware activity.
- **Regression:** Backend 6 config + 231 non-SQL PASS; owner/pagination SQL fixture 1/1 independently rerun PASS; Frontend 129/129, typecheck/build PASS. Historical 20 SQL tests không được tính là rerun.
- **Browser / delivery:** targeted post-restart Browser PASS cho account scope; FARM-ESP32-003 không kiểm tra bằng tài khoản khác. PR #63 đã merge từ head `fd91f36295be22dc803e63ed44104d70df50712c` qua merge commit `f746c060fb6959928c0d2f09130ff94d5ac16d57`; Backend và Frontend CI PASS workflow `47504600827`.
- **Roadmap verdicts:** monitoring software/runtime complete; full sensor integration incomplete until physical soil calibration; actuator control NO-GO.

### Snapshot trước runtime restart (historical, superseded)

- **SoilMoisture UI gate:** source fix PASS; requires the calibration flag plus a timezone-qualified effective timestamp. Historical data before that time is excluded from charts, stats, tooltips and CSV. Latest telemetry stays “Chưa có dữ liệu” because DTO lacks sensor-specific soil timestamp. Physical calibration remains DEFERRED.
- **Monitoring startup:** `http-monitoring` profile implemented and covered by config tests; explicit workers ON, command creation/dispatch OFF, ACK filter empty. Default profiles and appsettings remain fail-closed. Runtime profile restart not yet independently verified.
- **Regression:** Frontend 127/127 PASS, typecheck/build PASS; Backend focused config 6/6 PASS, non-SQL regression 231/231 PASS and WebAPI build PASS. 20 SQL integration tests are historical evidence, not rerun in this hotfix.
- **Browser acceptance:** Operator signed in manually; authenticated Sensors, Alerts, Dashboard and Device Detail checks PASS for the flows visible to the account. Access-token expiry recovered via refresh; later SignalR negotiate returned 200. FARM-ESP32-003 is outside account scope, so its alert is not Browser-verified. Soil stayed uncalibrated; WaterLevel remained binary; alert acknowledgement and command actions were not used.
- **Live status:** migration 8, aggregation 78/78 and alert operation PASS from Sprint 4C evidence. Command paths and actuator control remain disabled / NO-GO.

## Sprint 4 — backlog cập nhật

> Snapshot cập nhật ở đầu tài liệu là hiện hành. Các dòng Sprint 4B/4C bên dưới giữ lại bằng chứng theo thời điểm; không dùng trạng thái cũ trước live activation để mô tả runtime hiện tại.

### Sprint 4C live activation — 05/12/2026

- **Live DB migration 8:** DONE trên `SmartFarmMiniDb`; backup đã verify, schema/data post-check PASS. Không có lịch sử command bị sửa.
- **Live aggregation + alert workers:** ENABLED cho Development qua process-only dual opt-in; SQL bucket comparison 78/78 PASS, command creation/dispatch/ACK vẫn OFF.
- **Browser acceptance:** PASS for the tested authenticated Sensors/Alerts/Dashboard/Device Detail flows after operator sign-in; broader ownership/security and runtime profile restart were not tested.
- **SoilMoisture UI calibration gate:** SOURCE FIX and tested Browser states PASS; provenance cutoff enforced. Physical calibration remains deferred.
- **Soil physical calibration:** DEFERRED; không có ADC mốc đất khô/ẩm thực nghiệm.
- **Actuator/pump control:** NO-GO.

| Ưu tiên | Hạng mục | Trạng thái | Điều kiện tiếp theo |
|---|---|---|---|
| P1 | Sensor analytics + hourly aggregation | IMPLEMENTED; live worker enabled | S4C live validation: 78/78 raw hourly buckets match SQL. Historical Backend/SQL suite 250/250 PASS; not rerun in this hotfix. |
| P1 | Telemetry-driven alerts | IMPLEMENTED; live engine operational | Migration 8 already applied; actual offline/recovery events observed. Command creation/dispatch/ACK remain disabled. |
| P2 | Browser acceptance cho Sensors/Alerts | PASS for available owner scope; 003 UI not run | Current account correctly sees only its own device alerts. Live SQL/runtime evidence covers the FARM-ESP32-003 offline alert; owner-specific Browser access is unavailable and not required if isolation fixture passes. |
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

## Deadline delivery — open gates (07/12/2026)

- [ ] Camera Browser MCP acceptance after Chrome bridge trust is restored.
- [ ] Physical ESP32-CAM test only after explicit flash/test authorization and safe board/network configuration.
- [ ] Review/integrate the isolated manual irrigation branch; keep creation/dispatch disabled.
- [ ] Review/integrate the automatic evaluator branch; preserve dry-run only until acceptance gates pass.
- [ ] Full integrated Backend/Frontend regression after all sprint branches are assembled.
- [ ] Final academic report, presentation, demo evidence and source citations/screenshots.
- [ ] Resolve remote push approval block through the authorized approval path; do not bypass it.

Current safety: no physical pump/relay acceptance; ACTUATOR_CONTROL = NO-GO.

## Deadline delivery backlog — checkpoint 07/12/2026 evening

### P0 — trước feature freeze
- [ ] Khôi phục Browser MCP bridge; kiểm thử camera/manual page và ghi screenshot/evidence không chứa token.
- [ ] Hoàn thiện academic report từ `docs/project-report-draft.md`; đối chiếu từng claim với `.ai/PROGRESS.md` và reports, phân biệt simulation với phần cứng.
- [ ] Chuẩn bị presentation outline, demo walkthrough, screenshot checklist và evidence matrix.
- [ ] Publish camera/integration PR khi external Git approval được cấp qua luồng hỗ trợ; không bypass.

### P1 — software/hardware nếu đủ thời gian và phê duyệt
- [ ] Automatic irrigation: owner-scoped rule CRUD, persisted decision history, worker orchestration và UI explainability; giữ dry-run/default-off đến khi safety QA xong.
- [ ] Camera physical acceptance trên ESP32-CAM chỉ sau phê duyệt flash, xác minh model/camera, token và mạng LAN cô lập.
- [ ] Soil calibration bằng mẫu ADC khô/ẩm thực tế; không tự đặt calibration.
- [ ] Edge safety/manual actuator bench acceptance trên simulator hoặc tải an toàn và phê duyệt riêng. Hiện không cho phép bật command creation/dispatch.

### Trạng thái không thay đổi
- Monitoring runtime theo Sprint 4: PASS theo evidence trước đó.
- Camera software runtime: PASS giới hạn với synthetic provider; physical camera NOT VERIFIED.
- Manual irrigation: workflow phần mềm fail-closed đã test; thiết bị/actuator physical NOT VERIFIED.
- Automatic irrigation: dry-run evaluator; chưa hoàn tất toàn bộ feature.
- ACTUATOR_CONTROL: NO-GO.
# Deadline delivery — updated 07/12/2026

## Done in local integration
- [x] Automatic rule CRUD, bounded dry-run worker, evaluation history/API/UI.
- [x] Manual-session priority, rule-batch round-robin, bounded ended-session aggregation, HTTP 409 concurrency conflict.
- [x] Independent targeted QA and disposable LocalDB/API runtime checks; command table remains empty.
- [x] Academic draft/checklist and hardware operator guide refreshed.

## P0 before submission
- [ ] Complete authenticated Browser MCP acceptance using an operator-known test account; login/register render, form validation and protected-route redirect are already verified.
- [ ] Finish academic report, presentation, screenshots and evidence matrix; fill school/student placeholders from operator-provided facts.
- [ ] Review final source/docs and produce local code-freeze commit before 10/12.

## P1 / physical work (only when ready and separately approved)
- [ ] Soil calibration: collect 30+ dry and 30+ controlled moist-soil ADC samples; do not fabricate endpoints.
- [ ] ESP32-CAM: flash and LAN/auth/JPEG/MJPEG check only after explicit approval.
- [ ] Edge actuator safety: firmware currently has no relay/pump output; retain command creation/dispatch disabled and ACTUATOR_CONTROL NO-GO.

## Delivery constraints
- [ ] Remote push/PR only through an authorized approval path. Previous push was rejected; do not retry or bypass.
- [ ] No live database changes, MQTT command publication, firmware flash, or pump/relay operation in the current checkpoint.

## Phase 8 release blockers — 12/12/2026
- [ ] Improve Plant Doctor evidence grounding; add semantic source-entailment and adversarial prompt/image evaluation before public exposure. Current real-image assessment is NO-GO.
- [ ] Add public-grade distributed AI request/resource budgets or disable Plant Doctor in any public fallback release.
- [ ] Harden deployment process identity/startup cleanup, proxy request/body limits, CSP, snapshot/log retention and rehearse rollback.
- [ ] Prepare a sanitized demo database and restricted account policy; current Phase 8 LocalDB is acceptance/test data.
- [ ] Complete binary screenshot/PDF review with OCR or human inspection; current text-pattern scan is partial only.
- [ ] Verify custom domain/Cloudflare account, external HTTPS, SignalR/WebSocket and public authentication only after separate approval for Named Tunnel/DNS activation.
- [ ] Remove the obsolete rotated-password autofill entry from Chrome Password Manager.

---
