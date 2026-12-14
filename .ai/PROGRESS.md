# Smart Farm Mini — Tiến độ dự án

## Phase 5 final acceptance checkpoint — 08/12/2026

- Nhánh `integration/deadline-delivery`, baseline code commit `c0c5552` (`docs: finalize camera fallback verification status`). Source Screen Capture đã được commit trước đó tại `f045428`; academic artifacts và cập nhật dưới đây hiện là local, chưa commit/push.
- Backend regression tại source revision trước docs-only delta: **332 passed, 27 skipped, 0 failed**; snapshot store **5/5**. Frontend **157/157** (28 files), typecheck/build PASS. Camera upload migration fixture **1/1 PASS**. Native firmware test runner chưa sẵn có; không áp dụng kết quả host test khi chưa chạy.
- Isolated authenticated HTTP E2E trên `SmartFarmDeadlineHttpE2E_4d14d5ad6b0244328ba217c6dd4a8ded`: valid JPEG 201, gallery/image retrieval 200, invalid 400, oversized 413, unauthenticated 401, cross-owner 404, disabled/non-monitoring camera 409; DB insert failure được bù trừ, không để file/row mồ côi. Fixture có đúng 12 migration records, 5 users, 4 cameras, 1 snapshot, 0 DeviceCommands; MQTT disabled, command creation/dispatch/ACK disabled, automatic irrigation dry-run.
- Browser MCP **BLOCKED**: lần đầu đăng ký từ port 5292 bị CORS do API chỉ cho phép 5173; lần sau dùng origin 5173 nhưng Browser bridge bị treo/timeout và không trả được tab ổn định. Native screen picker, live preview, capture click, gallery persistence trong Chrome và media track release chưa được xác minh bằng trình duyệt thật. Không vượt trust boundary.
- Migration #8→#12 rehearsal **PASS chỉ trên clone disposable** `SmartFarmPhase5Migration12_5c7571a458bc415eaf6c86a0bb1281b2`: 12 history rows, EF no-drift, repeat update no-op, DBCC CHECKDB PASS, business counts/checksums giữ nguyên. Không áp dụng migration lên `SmartFarmMiniDb`; vẫn cần phê duyệt riêng. Independent QA source review PASS, nhưng độc lập chạy lại LocalDB/DBCC **BLOCKED**.
- Local plant demo dùng ảnh AI-generated ghi rõ không phải ảnh/footage ESP32-CAM, không phải telemetry; trang chỉ dùng asset cục bộ và không gọi mạng. ESP32-CAM vật lý DEFERRED/NOT VERIFIED; actuator control NO-GO.
- Academic source, speaker script, HTML presentation, DOCX text, Phase 5 acceptance report PDF và presentation PDF đã được cập nhật. DOCX chưa render qua Word/LibreOffice nên bố cục chưa được xác minh; academic-report PDF cũ không phải bản nộp cuối. Placeholder trường/sinh viên cần người dùng điền.


## Phase 5 camera status — supersedes earlier checkpoint (08/12/2026)

- Authenticated HTTP snapshot upload/gallery/image/ownership/error-cleanup E2E: **PASS** on a disposable fixture. Browser native picker, live preview, capture UI, gallery reload and media-track release: **BLOCKED** by Browser MCP timeouts.
- Screen Capture remains a software demo path; the user chooses the browser source, audio is disabled, and only an explicit JPEG capture is uploaded. No claim of ESP32-CAM footage or camera-online state.
- Physical ESP32-CAM: **DEFERRED / NOT VERIFIED**; no flash or boot/stream evidence. Migration #8–#12 rehearsal passed only on a disposable clone. `SmartFarmMiniDb` was not changed in this Phase 5 task.
- `ACTUATOR_CONTROL: NO-GO`; MQTT command creation/dispatch/ACK remain disabled.

## Deadline Delivery Phase 2 — 07/12/2026 (trạng thái mới nhất)

- Nhánh tích hợp local: `integration/deadline-delivery`; safety-fix source `da25b4f`. Chi tiết evidence: [SMARTFARM_DEADLINE_DELIVERY_PHASE2_REPORT.md](SMARTFARM_DEADLINE_DELIVERY_PHASE2_REPORT.md).
- Automatic irrigation software có owner-scoped rule CRUD, periodic bounded evaluation, persisted/paginated dry-run history và UI. Evaluation mặc định OFF; khi đánh giá chỉ cho phép DryRun. Không tạo command/publish từ worker.
- QA fix: manual InProgress/StopPending ưu tiên; keyset round-robin chống starvation; ended-session query gộp MAX; concurrent rule enable trả 409. Concurrent edit vẫn last-write-wins, chưa có concurrency token.
- Regression integration: Backend **320 passed, 25 skipped, 0 failed**; Frontend **146/146** khi giới hạn 4 workers, typecheck/build PASS. Lượt Frontend mặc định worker đầu có 3 lỗi dưới tải nhưng rerun giới hạn đạt.
- Independent QA: irrigation focused **38/38**, SQL disposable tests **2/2**; developer SQL targeted **3/3**. EF model drift: không có thay đổi kể từ migration 11.
- Disposable runtime `SmartFarmPhase2Runtime_20261207_A4B8C2`: 11 migrations; health DB Ready, MQTT Disabled, command create/dispatch false; sáu evaluation đều dry-run/không tạo command; DeviceCommands=0, SensorReadings=0. Không đụng DB dùng chung.
- API auth/device owner, sensor/alerts empty-state, rule history/pagination, command rejection và synthetic camera snapshot/JPEG/MJPEG đã smoke-test.
- Browser MCP đã kết nối sau checkpoint: Login/Register render, empty login validation và unauthenticated Dashboard redirect PASS. Fresh login/authenticated dashboard chưa kiểm tra do không có test credential có sẵn. Console có Google OAuth origin 403, font CORS trong scene iframe, THREE.Clock deprecation/FedCM AbortError; không quan sát trang trắng hoặc React render exception.
- ESP32-CAM, soil calibration và pump/relay chưa xác minh vật lý. ACTUATOR_CONTROL **NO-GO**. Push/PR chưa thực hiện; không bypass approval.

**Git handoff:** local branch ref `integration/deadline-delivery` được lưu trong repository gốc; TEMP worktree chỉ là working checkout, khôi phục bằng `git worktree add '<path>' integration/deadline-delivery`.

---

**Cập nhật:** 05/12/2026 (Asia/Saigon)
**Nhánh:** `feature/camera-monitoring`, baseline `develop` `f746c060fb6959928c0d2f09130ff94d5ac16d57`.

## Sprint 4 final closure — 05/12/2026

> Trạng thái tại closure mới nhất; các checkpoint Sprint 4 trước đó bên dưới chỉ là lịch sử. Báo cáo chi tiết: `.ai/SMARTFARM_SPRINT4_LIVE_ACTIVATION_REPORT.md` và `.ai/SMARTFARM_SPRINT4_ANALYTICS_ALERTS_REPORT.md`.

- Restart Development Backend một lần bằng profile `http-monitoring` sau graceful shutdown. Health: `SmartFarmMiniDb` Ready; MQTT TLS/8883 Connected, telemetry filter chính xác, SUBACK `GrantedQoS1`, telemetryReady=true; aggregation/alert workers Enabled; command creation/dispatch=false, ACK subscription=false.
- SQL hậu kiểm chỉ đọc: migration history 8; FARM-ESP32-001 online, telemetry mới được lưu (AirHumidity/AirTemperature/WaterLevel mỗi loại +4). Historical five `START_PUMP` commands giữ nguyên Pending/expired, attempts 0, lease trống.
- Worker verification: raw SQL đối chiếu aggregation 90 ngày: **87 expected / 87 actual, 0 missing, 0 orphan, 0 mismatched**; không có duplicate aggregate key hoặc duplicate unresolved alert key. Một `DEVICE_OFFLINE` alert của FARM-ESP32-001 phát sinh khi API dừng bảo trì rồi tự resolve sau telemetry phục hồi; alert FARM-ESP32-003 vẫn unresolved.
- Regression hiện tại: Backend independent fresh build PASS, 6 config tests PASS, 231 non-SQL tests PASS. SQL pagination/ownership fixture mới **1/1 PASS** độc lập trên database LocalDB duy nhất/disposable. Historical 20 SQL tests chưa chạy lại. Frontend **129/129 PASS**, typecheck/build PASS.
- Browser post-restart: **PASS** sau operator login. Dashboard, Device Detail, Sensors/30-day aggregate API, Alerts list/summary, protected-route refresh/session persistence, SignalR Connected, uncalibrated SoilMoisture, binary WaterLevel và disabled irrigation controls đã xác minh. FARM-ESP32-003 không kiểm tra bằng tài khoản không sở hữu thiết bị.
- Independent runtime QA: **PASS** bằng elevated read-only checks. Health Ready trên `SmartFarmMiniDb`, MQTT TLS Connected/GrantedQoS1, telemetryReady; command creation/dispatch/ACK tắt. SQL guard xác nhận 5 commands Pending/expired, attempts 0, lease trống, không có row mới.
- Git/PR: PR #63 đã merge; source head `fd91f36295be22dc803e63ed44104d70df50712c`, merge commit/develop HEAD `f746c060fb6959928c0d2f09130ff94d5ac16d57`. Backend/Frontend CI PASS workflow `47504600827`. Nhánh `feature/camera-monitoring` tạo từ develop mới nhất. SoilMoisture vật lý vẫn DEFERRED; `FULL_SENSOR_INTEGRATION_COMPLETE=NO`; `ACTUATOR_CONTROL=NO-GO`.
- Runtime caveats: một Dashboard render đầu sau Backend recovery còn trạng thái WebAPI/MQTT cũ; reload cập nhật thành Healthy/Connected. Google OAuth origin/FedCM 403 và font asset failure còn trong console; không quan sát API 500 hoặc uncaught React exception sau khi Backend Ready.
- Camera survey: repository hiện chỉ có README ESP32-CAM/OV2640 và nhãn UI “Chờ tích hợp phần cứng”; chưa có firmware, stream/snapshot API hoặc runtime camera. Cần xác nhận phần cứng và thiết kế quyền truy cập/retention trước khi triển khai.

### Historical hotfix checkpoint (superseded)

> Các mục Sprint 4/3A bên dưới là checkpoint lịch sử; snapshot mới nhất ở phần này và báo cáo final closure mới nhất là trạng thái có hiệu lực. Live DB hiện có tám migrations; workers đã được bật theo S4C.

- SoilMoisture presentation now fails closed across Dashboard, Device Detail, Sensors, historical and irrigation history views. A percentage is eligible only with `VITE_SOIL_MOISTURE_CALIBRATED=true`, an explicit timezone-bearing `VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC`, and a raw/aggregate timestamp at or after that cutoff. Latest telemetry has no per-sensor soil timestamp, so it remains “Chưa có dữ liệu” even when calibration metadata is configured. Historical points before the cutoff are excluded from chart, statistics, SVG tooltips and CSV; missing/invalid configuration hides all soil percentages. No database data/schema or firmware was changed.
- Frontend regression: **127/127 PASS** (23 files); typecheck and production build PASS. Vite retains the existing large 3D chunk warning. `HTMLCanvasElement.getContext()` warnings are from existing scene tests and did not fail the suite.
- Independent QA source/path review PASS; the QA agent reran Frontend 127/127, typecheck and build. Its Backend test command hit a DLL lock, so the coordinator reran focused config **6/6** and Backend non-SQL regression **231/231** with isolated output, without stopping the live API or touching DB/broker. SQL integration 20 tests remain historical Sprint 4 evidence, not rerun.
- Monitoring profile `http-monitoring` is present and tested: explicitly enables `RuntimeWorkers`, `SensorAggregation`, and `AlertEngine`; command creation/dispatch false and ACK subscription empty. Default `http`/`https` profiles and appsettings remain fail-closed. Exact profile runtime restart was not performed because the Development backend was already running and no safe graceful-control handle was available.
- Backend configuration focused tests: **6/6 PASS**; fresh WebAPI build PASS. Backend non-SQL regression: **231/231 PASS** with output isolated from the running WebAPI. The historical 20 SQL integration results are reused, not rerun, because no persistence/migration/aggregation/alert lifecycle code changed. An initial ordinary output build hit DLL locks; it was stopped and rerun successfully with an isolated output path.
- Browser MCP trust is available; operator manually logged in without sharing credentials. Sensors/Alerts/Dashboard/Device Detail flows visible to this account were checked: relevant API GETs returned 200, 30-day aggregate worked, device/severity/type/status filters matched the list/summary, SoilMoisture stayed uncalibrated, and refresh restored timestamps/readings. An expired access session first caused 401s, then refresh returned 200 and the next SignalR negotiate returned 200. FARM-ESP32-003's alert is outside this account's device scope and remains unverified in Browser; prior live SQL/runtime evidence is recorded separately. CSV control click was exercised; Chrome download bytes were not captured, while content handling is covered by unit tests.
- Existing live evidence remains: migration 8 applied once, 78/78 hourly buckets reconciled, alert engine operational, MQTT telemetry operational, and command creation/dispatch/ACK disabled. Physical soil calibration remains deferred; actuator control remains NO-GO.

## Sprint 4 — historical baseline trước S4C/final hotfix (superseded)

## Sprint 4C live activation update — 05/12/2026

- Live migration 8 đã được áp dụng cho đúng `SmartFarmMiniDb` trên `(localdb)\MSSQLLocalDB` sau backup COPY_ONLY/CHECKSUM và RESTORE VERIFYONLY. Hậu kiểm có đúng 8 history records, hai cột nullable và filtered unique index `IsResolved=0`; business counts/checksums khớp baseline.
- Normal Development WebAPI 5205 đang Ready trên `SmartFarmMiniDb`; MQTT TLS/8883 Connected, đúng telemetry filter/GrantedQoS1, telemetryReady=true. SensorAggregation và AlertEngine đang enabled bằng process-only dual opt-in. Command creation/dispatch và ACK subscription vẫn false.
- Live aggregation: 78/78 raw hourly buckets khớp SQL độc lập, không missing/orphan/mismatch. Live alerts quan sát được phù hợp trạng thái: FARM-ESP32-003 offline có một Critical alert; alert offline của FARM-ESP32-001 tự resolve sau telemetry reconnect.
- Frontend 5173 khởi động; `/`, `/sensors`, `/alerts` HTTP 200 SPA. Browser MCP vẫn BLOCKED do Chrome bridge chưa trusted. Source review phát hiện Sensors card có thể hiển thị raw SoilMoisture 0.00% khi telemetry cũ còn tồn tại; cần sửa để luôn tôn trọng trạng thái chưa hiệu chuẩn và thêm test.
- Soil calibration vật lý chưa thực hiện; actuator control vẫn NO-GO. Chi tiết live evidence: `.ai/SMARTFARM_SPRINT4C_LIVE_ACTIVATION_REPORT.md`.

- **Backend build:** PASS trên output riêng; chỉ có NU1900 vì NuGet vulnerability feed không truy cập được.
- **Backend current-source:** clean WebAPI/test build PASS; full suite với SQL opt-in **250/250 passed, 0 skipped/failed**, gồm 20 SQL integration tests trên disposable LocalDB fixtures. VSTest sandbox fail ban đầu do loopback TCP error 10013; chạy qua Windows host được cấp quyền PASS. Không dùng `SmartFarmMiniDb` làm fixture.
- **Frontend:** 115/115 tests PASS; `npm run build` (gồm typecheck) PASS. Independent QA rerun Alerts focused suite 9/9 PASS và typecheck PASS. Cảnh báo bundle chunk lớn thuộc scene 3D hiện có.
- **Implemented:** raw history tối đa 7 ngày; hourly aggregate API tối đa 90 ngày, chỉ bucket UTC hoàn chỉnh; worker bounded/idempotent và late-arrival window 48 giờ. WaterLevel biểu diễn nhị phân, không lấy trung bình làm phần trăm.
- **Alerts:** offline, stale AirTemperature/AirHumidity/WaterLevel, low-water debounce; phân biệt manual acknowledgement/recovery; summary/list dùng chung filter; pagination lùi trang sau khi xác nhận cảnh báo unresolved duy nhất. Active alert uniqueness có migration guard. Tests cover recovery và concurrent inserts.
- **An toàn runtime:** hai worker mặc định false; Development chỉ bật khi global `RuntimeWorkers:EnableInDevelopment=true` và cờ riêng worker true. Schema guard kiểm tra migration history, required columns/tables và exact unique-index predicate trước khi resolve repository; health báo runtime state đã lọc. Không apply migration hoặc bật writer lên `SmartFarmMiniDb`; command creation/dispatch false, ACK subscription off.
- **Browser MCP:** BLOCKED; Chrome bridge trả `browser-client is not trusted`. Không bypass. QA source review không thấy P0/P1; backend regression agent chạy lại full suite, nhưng QA agent không tự rerun suite. Browser UI runtime chưa xác minh.
- **Sprint 4B DB rehearsal:** read-only preflight xác nhận live DB có 7 migrations và chỉ migration 8 pending, không duplicate unresolved alerts. Backup COPY_ONLY/CHECKSUM và clone rehearsal PASS; clone có 8 history entries, duplicate guard fail-fast PASS trên fixture thứ hai. Live DB không đổi. Chi tiết ở `.ai/SMARTFARM_SPRINT4_RUNTIME_READINESS_REPORT.md`.
- **Worker clone runtime:** API isolated trên clone có health Ready, schema gate PASS, 90/90 batch backfill, 63/63 aggregate bucket khớp raw SQL; restart giữ nguyên aggregates/alerts/commands. Bốn alert rows trên clone phát sinh từ snapshot lịch sử, không mô tả sự cố vật lý.
- **Trạng thái Sprint 4:** implementation, full Backend/SQL regression và clone worker runtime PASS; Browser acceptance còn BLOCKED. QA source review không có P0/P1, nhưng không tự rerun full suite. Live aggregation/alert chưa bật; soil calibration DEFERRED; ACTUATOR_CONTROL NO-GO.

## Sprint 3A runtime recovery — 04/12/2026

- **Windows/LocalDB:** PASS. Windows host access hoạt động; LocalDB `MSSQLLocalDB`, database `SmartFarmMiniDb`; bảy migration IDs hiện diện. Chỉ đọc, không chạy migration.
- **Backend regression:** PASS: 192 passed, 16 opt-in SQL fixture tests skipped, 0 failed qua `dotnet test --no-build --no-restore`. Lần build/test có build bị file lock do WebAPI đang dùng output assemblies; service không bị dừng.
- **Frontend regression:** latest Sprint 3A **100/100 PASS**, focused Device Detail **11/11 PASS**, typecheck/build PASS. Backend historical full run **208/208 PASS**; lần mới nhất là no-build 192 passed / 16 skipped.
- **Device Detail và commands:** runtime PASS. FARM-ESP32-001 reconnect; SQL/API/UI cho thấy dữ liệu mới và online, Dashboard/Device Detail cập nhật không refresh rồi giữ dữ liệu khi reload. Năm command cũ vẫn Pending nhưng hết hạn, attempts=0, lease trống; không sửa hay dispatch.
- **Health:** PASS khi đọc lại: DB Ready, MQTT Connected, telemetry `GrantedQoS1`, telemetryReady=true; command creation/dispatch và ACK subscription đều false. Backend 5205, Frontend 5173 đang chạy.
- **Browser/auth:** Device Detail, command history, SignalR và refresh được xác minh bằng Browser MCP trong phiên. Fresh login do operator xác nhận; logout/protected-route được bảo đảm bởi acceptance 14/14 đã ghi trước đó. Chrome trust bridge không khả dụng khi thử lặp logout cuối phiên.
- **Sprint verdict:** `SPRINT_3A_SOFTWARE_COMPLETE: YES`; `SPRINT_3A_READY_FOR_PR: YES` cho phạm vi software-only. `SPRINT_3B_PHYSICAL_CALIBRATION: DEFERRED`; không có ADC soil endpoints thực nghiệm. `MONITORING_MVP_COMPLETE: NO`; `ACTUATOR_CONTROL: NO-GO`.
- **QA/incident:** independent QA PASS cho source/test review; không tuyên bố subagent tái chạy runtime/SQL. MQTT credential exposure cũ vẫn là rủi ro; operator đã báo revoke/rotate nhưng chưa xác minh độc lập với broker/IdP.

## Runtime Development

| Hạng mục | Trạng thái | Bằng chứng |
|---|---|---|
| Backend normal Development | PASS | Khởi động bằng `dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http`, không có cờ tạm. `/health/ready`: `SmartFarmMiniDb` Ready, EMQX TLS/8883 Connected, topic chính xác/`GrantedQoS1`, telemetryReady=true, command creation/dispatch=false, ACK subscription=false. Launch profile ghim các cờ an toàn để cấu hình kế thừa không bật lại. |
| MQTT → Backend → SQL | PASS | Hậu kiểm lần khởi động này: readings tăng 8.802→8.811; `FARM-ESP32-001` online và LastSeen cập nhật. 5 commands vẫn Pending, attempts=0, lease trống. |
| Configuration safety hotfix | PASS (source/tests) | `CommandQueue:CommandCreationEnabled` được bind từ section riêng và mặc định false; dispatch mặc định false; ACK filter mặc định rỗng. Backend suite 192 passed, 16 skipped, 0 failed; 5 config binding/launch-profile tests PASS. |
| Frontend normal Development | PASS (HTTP smoke) | Vite đang chạy 5173; GET `/` và `/dashboard` trả 200 với SPA HTML. Không sửa `.env.local`. |
| Dashboard / SignalR sau migration | PASS | Browser MCP Development 04/12/2026: dashboard/API render; `/hubs/sensors/negotiate` 200; SignalR Connected; telemetry thật và timestamp cập nhật. SQL latest AirTemperature 24.00, AirHumidity 71.60, WaterLevel 100.00 khớp dashboard. |
| Fresh login / logout / route protection | PASS | Browser MCP dùng account test operator cung cấp: login mới, session refresh, logout, 9 protected routes redirect về login, re-login PASS. Không lưu password/token. |

## Regression

- Backend full suite: **208/208 PASS**, gồm SQL integration **16/16 PASS** trên disposable fixtures theo kết quả gần nhất của revision hiện tại.
- Re-run ngày 04/12 trước Sprint 3A: Backend tiêu chuẩn **192 passed, 16 SQL fixture tests skipped, 0 failed**; Frontend lúc đó **80/80 passed**, typecheck/build PASS. Đây là snapshot cũ; latest Sprint 3A Frontend là **100/100**.
- Frontend latest Sprint 3A: **100/100 passed**; Device Detail focused tests **11/11 PASS**; typecheck và production build PASS.
- `git diff --check` và JSON cấu hình PASS.
- Browser console: OAuth origin 403/FedCM AbortError, CORS font trong iframe 3D và THREE.Clock deprecation vẫn còn; không chặn email/password login hoặc trang dashboard. Không có uncaught React rendering exception trong acceptance.

## Historical Development PR release gate — 04/12/2026 (superseded)

Đây là checkpoint trước khi hoàn tất Sprint 3A; trạng thái test/runtime/PR ở đây không còn là trạng thái hiện hành.

- SQL fixture regression mới chạy với `SMARTFARM_SQL_LEASE_TESTS=1`: **208/208 PASS, 0 skipped**; trong đó 16 SQL integration tests chạy trên hai LocalDB fixture tên duy nhất `SmartFarmLeaseIT_*`, không dùng `SmartFarmMiniDb` và không kết nối broker MQTT. TRX: `backend/SmartFarm.UnitTests/TestResults/final-sql-integration.trx`.
- Automated Development Acceptance 04/12/2026: **14/14 PASS**, gồm fresh login, dashboard/device/sensor, SignalR/realtime, refresh persistence, logout, 9 protected routes, re-login và command preservation. Xem `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`.
- Operator xác nhận credential autofill bị lộ trước đây đã được đổi; trạng thái **OPERATOR-CONFIRMED**, chưa có kiểm tra độc lập với IdP.
- `origin/develop` fetch xong, vẫn ở `ff0aa959c5f0a90f992141301a180cbddb6ced66`; branch hiện sáu commit ahead, không có thay đổi remote gây conflict. PR chưa push/tạo vì credential/auth gates chưa đạt.

## Database / migration

**Live migration hoàn tất 04/12/2026:** backup COPY_ONLY/CHECKSUM verify PASS; guarded adoption tạo sáu history rows; EF áp dụng duy nhất `20261125012849_AddDeviceCommandDispatchLeases`. Database có 14 user tables, đúng 7 history records, đủ 4 lease/expiry columns và `IX_DevCmds_DispatchLease`; fingerprints nghiệp vụ khớp ngay sau migration. Năm DeviceCommands vẫn Pending, không bị sửa status/payload; đều hết hạn sau backfill. Chi tiết ở `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`.

Ngày 03/12/2026 đã hoàn tất rehearsal riêng: backup `COPY_ONLY/CHECKSUM` được verify; clone `SmartFarmMini_Reconcile_20261203_15a5c6af` có sáu history rows adopted bằng guarded clone-specific procedure và migration #7 chạy qua EF; clean bootstrap `SmartFarmMini_CleanBootstrap_20261203_259acd65` được khởi tạo bằng cả bảy migrations. Clone và clean schema có cùng normalized fingerprint; năm command clone vẫn Pending nhưng đã hết hạn theo backfill `CreatedAtUtc + 10m`. SQL integration: 16/16 PASS trên fixtures riêng. Các clone/test DB và backup được giữ nguyên.

Chi tiết backup, schema differences, QA và live deployment blockers nằm trong `.ai/SMARTFARM_DATABASE_REHEARSAL_REPORT.md`.

## Login hotfix và credential finding — historical snapshot trước acceptance cuối

Ở checkpoint này, scene fallback/error boundary có automated tests và Browser MCP xác nhận `/login` render, nhưng fresh login chưa được thử. Một giá trị autofill đã xuất hiện trong tool output và được xử lý như credential có thể lộ; operator sau đó xác nhận credential đã được đổi. Xác nhận rotation là operator-provided, không được kiểm tra độc lập với IdP. Acceptance mới nhất và trạng thái hiện hành được ghi ở đầu tài liệu và trong `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`.

## Tiếp theo

1. Thu tối thiểu 30 mẫu ADC trong đất khô và 30 mẫu trong đất ẩm có kiểm soát; người vận hành hiện chưa thể lấy mẫu.
2. Thực hiện Browser MCP acceptance khi bridge trình duyệt khả dụng.
3. Chỉ sau edge-safety bench review mới xem xét manual irrigation; automatic irrigation là hạng mục sau đó.

Pump/relay control vẫn disabled; automatic irrigation chưa hoạt động. Không có hardware action hay MQTT command nào được thực hiện.

## Historical Sprint 3 checkpoint before runtime recovery — 04/12/2026 (superseded)

- Device Detail đã gọi latest readings cho đúng device ID thuộc tài khoản, chặn response/API và SignalR có device ID khác, hiển thị temperature/humidity/water level, calibration-aware soil, unsupported water temperature, timestamp, online/offline, stale, empty và error state. Unit tests: 10/10 PASS; live SQL/API comparison và Browser runtime chưa được xác minh trong lượt này.
- Trang Commands phân biệt Pending còn hạn (`Chờ xử lý`) và Pending hết hạn (`Đã hết hạn`) bằng `ExpiresAtUtc`; ranh giới là `now >= expiry` theo UTC. Attempt count/lease không được coi là bằng chứng publish; ACK giữ nhãn riêng, không đồng nghĩa đã chạy bơm. Frontend command tests: 11/11 PASS.
- Backend đã có SoilMoisture 0–100 validation, persistence, deduplication, latest/history và SignalR; không cần code/schema change. EF sentinel warning là DB default Pending=1 so với CLR enum sentinel 0; constructor đặt Pending rõ ràng.
- Firmware build-only: PASS với ESP32 DevKit; RAM 47,088 bytes (14.4%), Flash 913,885 bytes (69.7%). Firmware helper dùng ADC 12-bit GPIO34, trung bình 8 mẫu, hỗ trợ cả polarity và không publish SoilMoisture khi calibration thiếu/sai. Không flash.
- Soil calibration vật lý: BLOCKED vì operator chưa thể lấy mẫu; chưa có endpoint thực nghiệm và không có SoilMoisture calibrated telemetry.
- QA độc lập: Frontend 99/99, typecheck và production build PASS; Vite còn cảnh báo chunk >500 kB. Browser MCP BLOCKED do in-app bridge không được trust. Backend code không thay đổi; test rerun bị môi trường/testhost chặn; evidence suite trước đó 208/208 vẫn là baseline.

## Deadline delivery checkpoint — 07/12/2026

- Camera API runtime retest: PASS against isolated SmartFarmMini_CameraRuntime_20261207_757BAD8; fresh registration/login, authenticated provider listing, camera create/default-disabled, invalid request 400, cross-owner 404, snapshot create/list/JPEG retrieval. Synthetic provider status remains Offline by design; this is not physical-camera proof.
- Camera DTO runtime defect fixed in local commit e3ebce2; independent focused regression tests: 2/2 PASS. Independent full Backend test rerun at camera baseline: 248 passed, 21 opt-in SQL tests skipped, 0 failed. NuGet vulnerability feed warning NU1900 only.
- API health in isolated runtime: target DB Ready, MQTT Disabled, command creation/dispatch false. No production or prior E2E database touched.
- Browser MCP remains BLOCKED by trust bridge. ESP32-CAM and programmer availability confirmed; no flash authorization or physical runtime evidence.
- Automatic irrigation safety evaluator is dry-run only, 42/42 focused tests PASS on its isolated branch; not registered in DI or wired to command creation/worker.
- Manual irrigation implementation remains in progress on its isolated branch. ACTUATOR_CONTROL remains NO-GO.
- Academic report draft and demo checklist are present but require final integration and review.
- Remote push remains blocked by automatic approval review; no retry/workaround. No PR publication is claimed.

## Deadline delivery — integrated software checkpoint (07/12/2026 evening)

- Nhánh local `integration/deadline-delivery`, HEAD `fbec1fe`; worktree sạch. Không push/PR. Trạng thái này supersedes dòng open-gates của checkpoint sáng cùng ngày.
- Camera API runtime trên disposable DB/synthetic provider PASS cho register/login, camera CRUD/default-disabled, validation, owner isolation, snapshot/JPEG. Đây không phải camera hardware evidence. Browser MCP hiện BLOCKED do bridge không kết nối. ESP32-CAM và bộ nạp có sẵn theo operator; chưa flash.
- Backend full regression **311 passed, 22 skipped, 0 failed**. Irrigation focused **26/26**. Independent QA rerun **97/97 focused PASS**. SQL manual start concurrency **1/1 PASS** ở unique disposable LocalDB; fixture được giữ lại. Không chạm shared DB/broker/hardware.
- Frontend **142/142 PASS**, typecheck/build PASS; giữ cảnh báo chunks lớn. Manual UI dùng bounded start/stop API, owner/device gating, idempotency key, không dùng generic pump route.
- Manual workflow fail-closed: hết hạn hoặc ACK thiếu gây reconciliation conflict, không khẳng định bơm đã dừng; command flags vẫn false. Auto evaluator chỉ dry-run, không có đủ worker/rule-evaluation history để đánh dấu automatic irrigation hoàn tất.
- Camera remote publish bị automatic approval review từ chối; không bypass. Project report còn là draft. Soil calibration, camera physical verification và actuator verification chưa làm.
- `DEMO_READY=CONDITIONAL` cho telemetry/software; `CAMERA_SOFTWARE_COMPLETE=PASS có giới hạn`; `MANUAL_IRRIGATION_SOFTWARE_COMPLETE=PASS cho workflow fail-closed`; `AUTOMATIC_IRRIGATION_SOFTWARE_COMPLETE=NO`; `FINAL_INTEGRATION_COMPLETE=NO`; `ACTUATOR_CONTROL=NO-GO`.
- Next: phục hồi Browser bridge, hoàn thiện report/evidence, mở approval path cho push/PR, giữ toàn bộ command/actuator flags disabled.

## Phase 8 interrupted recovery — 12/12/2026

- Current local branch: `codex/phase8-release-candidate`; accepted Phase 7/security integration merge commit `594218a`. Phase 8 completion changes are staged separately for local commit. Full preservation state is in `.ai/PHASE8_RECOVERY_CHECKPOINT.md`.
- Patched SDK/runtime verified (SDK 10.0.405; .NET/ASP.NET Core 10.0.16). Current WebAPI vulnerability audit: no vulnerable packages. Request logging is sanitized and tested.
- Backend suite after session-revocation change: **379 passed, 31 skipped**. Authenticated logout-all + disposable SQL test: **2/2 passed**. Browser MCP logout-all returned 200; exact disposable DB reports 0 active refresh sessions for the tested account. Remove the obsolete autofill entry locally.
- Frontend baseline **175/175**, typecheck and production build PASS; large Sylva chunk warning remains. Local guarded proxy/runtime was verified; only launcher-owned API/proxy processes were stopped after checks.
- Plant Doctor local inference works on Qwen3-VL 2B Q4, but real-image/RAG semantic grounding **FAIL/NO-GO** because unsupported scene/disease claims were observed. Process-local AI limits do not establish public abuse resistance.
- Disposable SQL migration/rollback and session-isolation evidence PASS. No SmartFarmMiniDb access, live migration, firmware, MQTT command, actuator, DNS or tunnel action.
- Public demo **BLOCKED**: no sanitized public DB, semantic grounding failure, process-recovery/body/connection/CSP/retention gaps, and no domain/DNS/Tunnel/external HTTPS verification. DNS/Tunnel requires separate explicit approval after blockers close.
- Actuator command/dispatch/ACK remain disabled; automatic irrigation is dry-run only; ACTUATOR_CONTROL remains **NO-GO**.

## Phase 8 final local closure — 12/12/2026

- Phase 7/security integration merge `594218a7d26561e1b89b6d8097a3ebbf64c5dea0` and Phase 8 local completion are committed on `codex/phase8-release-candidate`; final HEAD is recorded in `.ai/PHASE8_RECOVERY_CHECKPOINT.md`. No push, PR, DNS, Named Tunnel or public exposure occurred.
- Final local evidence remains: Backend 379 passed/31 skipped; logout-all focused SQL/controller tests 2/2, independently rerun; Frontend 175/175 with typecheck/build PASS; package audits found no vulnerable packages in the checked projects. WebGL and Google OAuth console findings remain separate technical issues.
- Plant Doctor is an experimental local advisory only. Real-image runs showed unsupported scene/disease claims and citations were not semantically grounded; public diagnosis remains **NO-GO**. Sparse inference timings and point-in-time RAM figures are not a capacity/reliability benchmark.
- Security closure for the affected disposable account: all refresh sessions were revoked and independently confirmed inactive; the previously exposed access token had expired. Remove any obsolete saved autofill entry in Chrome Password Manager. PDF/DOCX binary content was not OCR-scanned, so publication secret review is incomplete.
- Public deployment remains **NO-GO**: no sanitized public database, no verified distributed abuse controls, process/proxy hardening gaps, and no domain/DNS/Tunnel/HTTPS/external SignalR verification. Any exposure requires resolving blockers and separate operator authorization.
- Local demo processes were stopped. No live DB, firmware, MQTT command, actuator, cloud, DNS, or remote Git action was performed. `ACTUATOR_CONTROL: NO-GO`; automatic irrigation remains dry-run only.
