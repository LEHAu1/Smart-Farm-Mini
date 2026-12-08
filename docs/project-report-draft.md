# BÁO CÁO ĐỒ ÁN — SMART FARM MINI

> **Bản review học thuật — cập nhật 08/12/2026.** Nhánh `integration/deadline-delivery`, code baseline `c0c5552` và feature commit `f045428`. Backend regression: 332 passed, 27 skipped, 0 failed; Frontend 157/157, typecheck/build PASS; camera upload HTTP E2E và migration #8–#12 rehearsal đạt trên disposable fixtures. Browser MCP native-picker acceptance và independent LocalDB/DBCC rerun còn BLOCKED. Không có kết quả camera/actuator vật lý mới. Các trường học thuật `[ ... ]` cần được điền theo mẫu chính thức.

**Trường/Khoa:** [Tên trường/khoa]
**Học phần:** [Tên học phần]
**Giảng viên hướng dẫn:** [Họ tên]
**Sinh viên:** [Họ tên, mã sinh viên]
**Thời gian:** [Học kỳ/năm học]

## Tóm tắt

Smart Farm Mini là hệ thống IoT quy mô nhỏ để thu thập dữ liệu cảm biến, lưu lịch sử, theo dõi cảnh báo và hiển thị số liệu trên Dashboard. ESP32 gửi telemetry qua MQTT đến ASP.NET Core Web API. Backend xác thực dữ liệu, lưu SensorReading bằng Entity Framework Core/SQL Server, rồi phát cập nhật tới trình duyệt qua SignalR. Frontend React/TypeScript cung cấp xác thực, quản lý thiết bị, Dashboard, Sensors, Alerts, Irrigation và camera monitoring.

Các checkpoint HIL trước đây đã xác nhận telemetry ESP32 → MQTT → Backend → SQL → Dashboard cho nhiệt độ, độ ẩm không khí và trạng thái phao. Ở Phase 5, source có 12 EF migrations; clone rehearsal áp dụng migrations #9–#12 sau khi restore baseline 8 migrations, tạo đủ 12 history records, không có model drift, lần update lặp là no-op, DBCC CHECKDB PASS và business counts/checksums được giữ nguyên. Rehearsal chỉ dùng clone disposable, không áp dụng lên `SmartFarmMiniDb`. Backend regression hiện tại: 332 passed, 27 skipped, 0 failed; Frontend 157/157, typecheck/build PASS. Authenticated HTTP snapshot E2E PASS trên database disposable; Browser MCP native picker, preview, capture UI, gallery reload và track cleanup còn BLOCKED do bridge timeout. Camera vật lý DEFERRED/NOT VERIFIED; YL-69 chưa hiệu chuẩn theo đất. ACTUATOR_CONTROL vẫn NO-GO.

**Từ khóa:** IoT, ESP32, MQTT, ASP.NET Core, SQL Server, SignalR, telemetry, cảnh báo, camera.

## 1. Giới thiệu

### 1.1 Bối cảnh và vấn đề

Theo dõi cây trồng thủ công khó phát hiện biến động môi trường, mất kết nối node hoặc trạng thái nước. Đồ án xây dựng một đường dữ liệu có thể quan sát và kiểm tra: thiết bị → MQTT broker → backend → database → giao diện realtime.

### 1.2 Mục tiêu

- Thu thập và lưu telemetry từ node ESP32.
- Cung cấp API, xác thực và quản lý thiết bị theo quyền sở hữu.
- Hiển thị dữ liệu mới qua Dashboard/SignalR và xem lịch sử.
- Phát hiện một số trạng thái vận hành như thiết bị offline, dữ liệu cũ và nước thấp.
- Bổ sung nền tảng camera monitoring có owner scope và giới hạn tài nguyên.
- Giữ điều khiển vật lý fail-closed cho tới khi hoàn tất kiểm chứng an toàn.

### 1.3 Phạm vi

**Có bằng chứng:** auth, device management, telemetry MQTT, SQL persistence, SignalR, Dashboard, sensor history/aggregates, alerts; camera API/UI/software và firmware reference đã build. Browser Screen Capture là nguồn ảnh demo do người dùng chọn trong trình duyệt, tách biệt với camera ESP32.

**Chưa nghiệm thu:** SoilMoisture đã hiệu chuẩn; WaterTemperature vật lý; ESP32-CAM vật lý/stream (DEFERRED, NOT VERIFIED); Browser Screen Capture acceptance (BLOCKED: Browser MCP timeout; HTTP E2E đã PASS); telemetry mới từ thiết bị trong Phase 3; automatic irrigation trên telemetry/calibration thật; bơm/relay thật. Browser software acceptance trên dữ liệu synthetic đã PASS riêng tại Phase 3.

**Ngoài phạm vi:** nhận diện bệnh cây bằng AI, time-lapse, continuous video recording, triển khai camera công khai.

## 2. Yêu cầu hệ thống

### 2.1 Chức năng

| ID | Yêu cầu | Bằng chứng hiện có |
|---|---|---|
| FR-01 | Đăng ký/đăng nhập và API được bảo vệ | Backend tests; Phase 3 Browser MCP xác nhận đăng ký, fresh login, session sau refresh, logout và redirect route được bảo vệ trên fixture cô lập. |
| FR-02 | Quản lý thiết bị thuộc tài khoản | API/UI và test authorization/ownership. |
| FR-03 | Nhận telemetry, kiểm tra contract và lưu reading | HIL trước đây PASS cho AirTemperature, AirHumidity, WaterLevel; duplicate message đã được test E2E trước đó. |
| FR-04 | Cập nhật Dashboard realtime, giữ dữ liệu sau reload | HIL/Browser checkpoint trước đây PASS. |
| FR-05 | Sensor history và hourly aggregates | Raw history tối đa 7 ngày; aggregate API tối đa 90 ngày. |
| FR-06 | Alert list/filter/ack/recovery | Sprint 4 reports ghi nhận source, test và runtime evidence. |
| FR-07 | Camera list/detail/status/stream/snapshot | Browser MCP Phase 3 đã kiểm tra UI/test provider/snapshot tổng hợp. Screen Capture demo software dùng `getDisplayMedia` để người dùng chọn nguồn, xem preview và upload JPEG; HTTP E2E đã PASS; Browser native picker/preview/gallery acceptance còn BLOCKED. ESP32-CAM vật lý DEFERRED/NOT VERIFIED; build-only/COM4 diagnosis không xác nhận boot, snapshot hay stream thật. |
| FR-08 | Quản lý irrigation rules/logs | CRUD/UI có; không có nghĩa automatic physical control đã hoàn tất. |
| FR-09 | Manual pump request | Command queue/API có trong source; Development demo giữ creation/dispatch tắt, không xác nhận bơm hoạt động. |
| FR-10 | Automatic evaluation history | Source có migration, worker opt-in, owner-scoped paginated history API và UI; isolated runtime dùng dry-run; không phải điều khiển vật lý. |

### 2.2 Phi chức năng

Bảo mật owner-scoped, secrets ngoài source; fail-closed khi control disabled; UTC timestamps; idempotent/deduplication; pagination và bounded I/O; automated tests dùng fixtures cô lập.

## 3. Tác nhân và use cases

Tác nhân: người dùng đã xác thực; ESP32 telemetry node; MQTT broker; backend; ESP32-CAM tương lai; synthetic provider chỉ cho Testing.

Use case chính: đăng nhập → chọn thiết bị của mình → nhận telemetry → xem Dashboard/History → xử lý cảnh báo. Camera use case: quản lý metadata camera và xem status/stream/snapshot thông qua backend proxy. Tưới: quản lý rule/log/command workflow phần mềm; không mô tả là hệ thống tự tưới đã được xác minh.

~~~mermaid
flowchart LR
  User[Người dùng] --> Auth[Đăng ký / đăng nhập]
  User --> UI[Dashboard / Sensors / Alerts]
  ESP[ESP32 telemetry] -->|MQTT QoS 1| Broker[EMQX / Mosquitto]
  Broker --> API[ASP.NET Core Web API]
  API --> DB[(SQL Server)]
  API -->|SignalR| UI
  User --> CamUI[Camera UI]
  API -->|Authenticated private proxy| Cam[ESP32-CAM reference — DEFERRED]
  LocalPlant[Local HTML plant illustration — no network] -->|User-selected getDisplayMedia| ScreenCapture[Browser screen capture demo]
  ScreenCapture -->|One JPEG upload; not telemetry| CamAPI[Camera snapshot API]
  CamAPI --> Snap[Private snapshot + CaptureSource]
~~~

## 4. Kiến trúc

Backend chia thành SmartFarm.Domain, SmartFarm.Application, SmartFarm.Infrastructure, SmartFarm.WebAPI và SmartFarm.UnitTests. Domain chứa entity/rules; Application chứa service/contracts/DTO; Infrastructure cài EF Core, repositories, MQTT và storage; WebAPI là REST/SignalR composition root. Camera source chỉ do operator cấu hình phía server, không nhận URL tùy ý từ browser.

## 5. Cơ sở dữ liệu

EF Core migrations mô tả các bước cập nhật schema và cần được đối chiếu với database lineage trước khi áp dụng [2].

SmartFarmDbContext ánh xạ Identity và các nhóm: RefreshTokens, Devices, SensorReadings, SensorReadingAggregates, IrrigationRules, IrrigationLogs, Alerts, DeviceCommands, SystemLogs, Cameras, CameraSnapshots.

| Nhóm | Vai trò |
|---|---|
| AppUser / Devices | Chủ sở hữu và danh tính thiết bị. |
| SensorReadings / Aggregates | Mẫu thô và tổng hợp theo giờ. |
| Alerts | Cảnh báo theo thiết bị, trạng thái resolve. |
| IrrigationRules / Logs | Cấu hình và nhật ký tưới; không chứng minh automatic control. |
| DeviceCommands | Pending/expiry/lease/attempt/ACK/completion lifecycle; runtime demo disabled. |
| Cameras / CameraSnapshots | Metadata; JPEG đặt ngoài SQL trong private storage. `CaptureSource` separates provider snapshots from browser screen-share demo uploads. |

~~~mermaid
erDiagram
  APP_USERS ||--o{ DEVICES : owns
  DEVICES ||--o{ SENSOR_READINGS : produces
  DEVICES ||--o{ SENSOR_READING_AGGREGATES : summarized_as
  DEVICES ||--o{ ALERTS : raises
  DEVICES ||--o{ IRRIGATION_RULES : configures
  DEVICES ||--o{ IRRIGATION_LOGS : records
  DEVICES ||--o{ DEVICE_COMMANDS : receives
  APP_USERS ||--o{ CAMERAS : owns
  DEVICES o|--o{ CAMERAS : associated_same_owner
  CAMERAS ||--o{ CAMERA_SNAPSHOTS : metadata
~~~

ERD trên là khái quát; đối chiếu cuối cần dùng migration và ModelSnapshot. Source hiện có 12 migrations. Migration 11, `20261207142449_AddAutomaticIrrigationEvaluationHistory`, adds `IrrigationEvaluationHistory`, restrictive FKs to device/rule, an index for device/time, a unique rule/bucket index, and a check constraint enforcing dry-run/no-command records. Migration 12, `20261208082437_AddCameraSnapshotCaptureSource`, adds non-null `CameraSnapshots.CaptureSource` (`nvarchar(32)`, default `PROVIDER_CAPTURE`) to distinguish provider-generated snapshots from browser Screen Capture uploads. A Phase 5 restored disposable clone has all 12 migration history records after applying migrations #9–#12. EF reported no model drift, repeat update was a no-op, and DBCC CHECKDB passed. This proves rehearsal only on that disposable clone, not on SmartFarmMiniDb. `SmartFarmMiniDb` historical evidence remains 8 records; no live database update is claimed here.

## 6. API và realtime

Nhóm API tiêu biểu: /api/Auth/*, /api/Devices, /api/devices/{id}/sensors/latest|history|aggregates, /api/alerts, /api/devices/{id}/irrigation-rules, /api/devices/{id}/irrigation-evaluations?pageNumber=1&pageSize=20, /api/irrigation-logs, /api/devices/{id}/commands, /api/cameras. Evaluation history là endpoint owner-scoped, phân trang (page size tối đa 100). Chi tiết request/response xem docs/frontend-api-mapping.md.

SignalR đẩy telemetry/status về client; cơ chế này hỗ trợ server đẩy dữ liệu realtime tới ứng dụng web [3]. Dashboard đã được HIL xác nhận cập nhật không reload ở checkpoint trước. Không dùng MQTT PUBACK làm bằng chứng UI nhận dữ liệu hay actuator đã hoàn thành.

## 7. MQTT và telemetry

Telemetry topic: smartfarm/device/{deviceCode}/telemetry. Mẫu gồm messageId, sensorType, value, unit, recordedAtUtc. Broker authentication/ACL được cấu hình ngoài source. MQTT QoS 1 là cơ chế giao nhận “at least once” và PUBACK xác nhận protocol receipt; điều đó không xác nhận hành động vật lý [1].

Development HIL trước đây xác minh luồng ESP32 → EMQX → backend → SQL → Dashboard. MQTT command/ACK contract tồn tại trong source nhưng điều khiển vật lý hiện NO-GO.

## 8. Phần cứng và sensors

Theo firmware/esp32-controller/README.md, demo gồm ESP32 DevKit V1, DHT11, YL-38/YL-69 raw ADC và phao.

| Sensor | Trạng thái |
|---|---|
| AirTemperature (DHT11) | Telemetry/persistence/dashboard được HIL xác minh trong checkpoint trước. |
| AirHumidity (DHT11) | Telemetry/persistence/dashboard được HIL xác minh trong checkpoint trước. |
| WaterLevel (float switch) | Nhị phân 0/100; HIL transition PASS có điều kiện; không phải phần trăm liên tục. |
| SoilMoisture (YL-69) | Raw ADC trên GPIO34 (ADC1); chưa có mốc đất khô/ẩm để xác minh calibration. GPIO34 thuộc nhóm chỉ-input trên ESP32 [4]. |
| WaterTemperature | Chưa có DS18B20 trong sơ đồ demo hiện tại. |

ESP32-CAM reference hướng tới AI Thinker/OV2640, health, authenticated JPEG snapshot và bounded MJPEG. PlatformIO build PASS không chứng minh board/stream thật. Physical ESP32-CAM hiện DEFERRED/NOT VERIFIED. Browser Screen Capture là luồng phần mềm riêng: người dùng chủ động chọn một nguồn màn hình qua `getDisplayMedia`, xem preview không có audio và có thể tải một JPEG demo lên API; ảnh đó không phải footage ESP32-CAM, không cập nhật trạng thái online của camera và chưa có Browser native-picker acceptance; HTTP multipart E2E đã xác minh trên database disposable. Bearer token đi qua HTTP nên chỉ dùng LAN cô lập tin cậy; không mở port ra Internet.

## 9. Irrigation workflow và safety

Backend đã bổ sung workflow manual có owner-scoped start/stop, thời lượng giới hạn, idempotency, bảo vệ cạnh tranh, safety gates, command correlation và trạng thái session. API/UI chỉ báo command đã được xếp hàng hoặc được thiết bị ACK; không khẳng định trạng thái bơm vật lý nếu chưa có bằng chứng riêng. Khi START/STOP Pending hết hạn hoặc trạng thái thiết bị không rõ, API trả yêu cầu reconciliation và giữ session ở trạng thái safety-blocking. ACK muộn bị bỏ qua; báo cáo Completed một pha chỉ được nhận trước expiry.

Các cấu hình hiện tại giữ `ManualIrrigation.Enabled=false`, `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`, ACK subscription tắt, `AutomaticIrrigation.EvaluationEnabled=false` và `DryRun=true`. Source có bounded periodic evaluation worker; worker dừng fail-closed nếu `DryRun` không bật, đánh giá theo batch, lưu history và purge theo retention. Evaluator có safety gates cho thiết bị active/online, heartbeat, WaterLevel, soil calibration/freshness, cooldown, hysteresis và thời lượng tối đa. Endpoint history owner-scoped có pagination; UI phân biệt lịch sử rỗng với lỗi endpoint và hiển thị decision/reasons, dữ liệu đầu vào, timestamp, dry-run và trạng thái command-created. Quyết định hiện luôn là `IsDryRun=true`, `CommandCreated=false`. Worker mặc định không chạy trong Development; isolated runtime evidence ghi nhận một dry-run evaluation, không chứng minh worker tự chạy định kỳ trong môi trường Development hoặc khả năng trên dữ liệu cảm biến thật. ACTUATOR_CONTROL vẫn NO-GO.

Các bài test dùng fake publisher và fixture cô lập. Không publish MQTT, không vận hành relay/bơm. Kiểm thử vật lý/manual actuator cần một kế hoạch bench và phê duyệt riêng.
## 10. Bảo mật

- JWT-protected endpoints và owner scoping.
- MQTT/provider secrets lấy từ secret store/environment; không đưa vào Git/report.
- Camera outbound destination là IP private operator-allowlisted, redirect disabled, kích thước/thời gian/concurrency/storage có giới hạn.
- Command flags fail-closed; worker có opt-in và schema guard.
- Phase 5 clone rehearsal applied migrations #9–#12 to a unique disposable restored clone. `SmartFarmMiniDb` was not accessed or changed during this rehearsal and still requires its separately approved migration process.
- Camera không public; MQTT ACK không được diễn giải thành pump completion.

## 11. Kiểm thử và kết quả

### Bằng chứng tích hợp trên candidate `da25b4f` — phạm vi cần phân biệt

- Backend automated regression: **320 passed, 25 skipped, 0 failed** trên source integration. Hai mươi lăm test SQL opt-in bị skip trong full suite này; independent QA chạy **38/38** focused tests và **2/2** SQL tests riêng cho safety fixes.
- SQL integration: developer **3/3**, independent QA rerun **2/2** cho round-robin/wraparound, 250 ended sessions và concurrent rule enable trên LocalDB disposable. Không dùng `SmartFarmMiniDb`; đây không phải deployment lên database dùng chung.
- Frontend: lượt full suite với worker giới hạn **146/146 PASS**, typecheck/build PASS. Lượt mặc định concurrency trước đó có 3 lỗi do timeout/assertion dưới tải; rerun giới hạn worker đạt. Phase 3 Browser MCP xác nhận authenticated dashboard, sensors/history, alerts, camera synthetic provider, irrigation dry-run, refresh persistence, logout/protected route và owner isolation trên disposable fixture. Dữ liệu readings/alert là synthetic SQL fixture; không có MQTT ingestion hay realtime sensor event trong lần này.
- Isolated hosted runtime historical checkpoint: `SmartFarmPhase2Runtime_20261207_A4B8C2` có 11 migration records, DB Ready, MQTT Disabled, command creation/dispatch false, ACK filter blank. Đây là kết quả trước migration #12. API acceptance ghi nhận 4 test users, 2 devices, 1 rule, 6 dry-run evaluations, 0 commands, 0 sensor readings, 1 synthetic camera/snapshot. Cả 6 evaluations đều `IsDryRun=1, CommandCreated=0`. Auth/register-login-me, ownership denial, sensors/alerts empty-state, dashboard, rule/history/pagination, manual/pump rejection (409), camera synthetic snapshot/JPEG/MJPEG đều được smoke-test.
- Worker được bật riêng trong Testing runtime với `DryRun=true`; đây không phải Development default hay real telemetry acceptance. Appsettings mặc định evaluation OFF. Dry-run worker chỉ persist evaluation history, không tạo command.

### Phase 4 — firmware safety, build và DB clone rehearsal (08/12/2026)

- Backend focused MQTT publisher tests: **6/6 PASS**; payload được chuẩn hóa UTC và có `expiresAtUtc`.
- Native host tests trên final source: **16 actuator-safety test routines** và **31 protocol assertions**, mỗi executable được chạy bởi coordinator và rerun độc lập bởi QA; tất cả exit code 0. PlatformIO `esp32dev` build-only: **PASS**. Có cảnh báo C4996 `strcpy` trong test fixture; không flash ESP32 và không kết nối broker.
- Firmware command path và GPIO output giữ compile-time disabled. STOP watermark/untrusted-UTC latch được đưa vào NVS ledger; host fake mô phỏng reboot và từ chối queued START cũ. NVS power-loss thật chưa thử; blob NVS định dạng cũ fail-closed và cần quy trình phục hồi trước mọi build cho phép command. Wiring/polarity/sensor interlock chưa xác minh, nên ACTUATOR_CONTROL vẫn NO-GO.
- Historical live preflight trên `SmartFarmMiniDb` chỉ đọc: 8 migration records, 3 users, 3 devices, 25.531 readings, 5 `START_PUMP` Pending. Backup COPY_ONLY/CHECKSUM đã `RESTORE VERIFYONLY`; clone rehearsal khi đó đạt 11/11 migrations. Cả hai kết quả có trước migration #12; không dùng chúng làm bằng chứng migration #12 đã rehearsal hoặc apply. Không chạy migration hoặc ghi dữ liệu lên live DB trong công việc tài liệu hiện tại.
- Camera COM4 được operator nhận diện là ESP32-CAM; sau thao tác RESET, mở COM4 bị Windows từ chối quyền truy cập. Không có serial boot line được xác minh, không flash. Browser MCP không được sử dụng trong Phase 4; các kết quả Browser ở phần trên là evidence của Phase 3.
- Báo cáo chi tiết: `.ai/PHASE4_HOST_CPP_TEST_REPORT.md` và `.ai/PHASE4_LIVE_DB_REHEARSAL_REPORT.md`. Cả hai database rehearsal artifacts được giữ lại; live migration cần phê duyệt riêng.
- Các kết quả Phase 4 ở trên là evidence có phạm vi/revision theo báo cáo test. HEAD hiện tại là `1b02a5b`; kết quả riêng cho working-tree delta được ghi tại mục Phase 5 bên dưới và không áp ngược cho revision Phase 4.

### Phase 5 — xác minh firmware working-tree delta (08/12/2026)

- Phạm vi source: baseline commit `1b02a5b` cộng đúng năm file firmware thay đổi trong working tree; không bao gồm tuyên bố về các file khác.
- Native host tests trên delta hiện tại: **17 actuator-safety routines** và **31 command-protocol assertions**, tất cả hoàn tất thành công. Full Backend SQL opt-in suite: **347/347 PASS**. PlatformIO firmware build cuối: **PASS**. Independent QA execution rerun cho host tests không được hoàn tất trong checkpoint cuối; source review không được gọi là independent execution PASS.
- Đây là kiểm tra source/fake host và build, không phải test board. NVS write-failure/reboot thật chưa xác minh; GPIO/command output vẫn hard-disabled; không relay/pump. `ACTUATOR_CONTROL: NO-GO`.

### Bằng chứng nền trước candidate hiện tại (không phải regression trên `9ce4b73`)

- Backend trên nhánh `integration/deadline-delivery`, code revision `fbec1fe`: **311 passed, 22 skipped, 0 failed**. Các test SQL opt-in bị skip trong full suite tiêu chuẩn.
- Irrigation/ACK focused regression: **26/26 PASS**. Independent QA trên isolated worktree: **97/97 PASS**.
- Manual start concurrency SQL: **1/1 PASS** ở test LocalDB duy nhất/disposable; QA độc lập chạy lại **1/1 PASS** bằng fixture riêng. Fixtures được giữ lại, không dùng database ứng dụng.
- Frontend sau manual irrigation UI: **142/142 PASS**, typecheck và production build PASS. Build còn cảnh báo 3D chunks lớn.
- Camera API runtime: PASS trong process/environment cô lập và disposable SQL, synthetic provider; register/login, camera create/list, input validation, owner isolation và snapshot/JPEG retrieval đã thử. Synthetic provider báo Offline theo thiết kế, không phải camera vật lý.
- Camera migration đã được rehearsal trên disposable DB. Không áp dụng migration camera/manual lên `SmartFarmMiniDb`.
- ESP32-CAM reference firmware build PASS theo evidence Sprint 5A; không flash.

### Phần chưa có bằng chứng runtime/phần cứng

Phase 3 Browser MCP có authenticated UI evidence trên runtime cô lập, với thiết bị, readings, alert và camera provider được gắn nhãn synthetic. Google OAuth origin allow-list tiếp tục trả 403; font CORS từ scene iframe còn lại nhưng không làm trắng trang hoặc chặn email/password login trong acceptance. ESP32-CAM và bộ nạp có sẵn theo operator, nhưng camera vật lý chưa được flash/kiểm chứng. Soil calibration vẫn thiếu mẫu ADC khô/ẩm thực tế. Không có bằng chứng physical pump/relay hoặc automatic watering. Regression của Phase 3 chạy trên nhánh integration/deadline-delivery; không suy rộng kết quả đó thành trạng thái một nhánh khác.

Các kết quả HIL telemetry, SignalR, Dashboard, alert/aggregation và refresh persistence trong báo cáo Sprint 4 là bằng chứng lịch sử đã nghiệm thu; không phải lượt chạy lại trong Sprint 5. Chỉ các kết quả có report và revision cụ thể mới được dùng làm evidence trước khi nộp.
## 12. Hạn chế và hướng phát triển

Camera software API và authenticated Browser UI đã chạy trong môi trường cô lập với synthetic provider. Screen Capture software đã có automated tests và authenticated HTTP E2E trên fixture disposable; native browser picker/preview/gallery acceptance còn BLOCKED do Browser MCP timeout. Ảnh tải lên chỉ là demo, không phải ESP32 footage. Physical ESP32-CAM DEFERRED/NOT VERIFIED; serial qua COM4 không có boot confirmation. Soil calibration chưa có ADC samples; WaterTemperature chưa tích hợp. Manual irrigation workflow là phần mềm fail-closed nhưng chưa được chấp thuận vận hành thật; trạng thái mơ hồ cần được đối soát thủ công. Automatic irrigation có migration, evaluator, opt-in worker, history API/UI ở chế độ dry-run; mặc định worker tắt, và không có bằng chứng evaluation trên dữ liệu vật lý hoặc actuator. Phase 5 host tests là fake-based; NVS write failure/reboot và output GPIO thực chưa xác minh. Không hạng mục nào trong số này chứng minh actuator vật lý hoạt động.

Hướng tiếp theo trước ngày nộp: thu ADC mẫu đất khô/ẩm có kiểm soát; khôi phục Browser MCP ổn định để acceptance native picker/preview/gallery/track cleanup; independent QA rerun clone migration #8–#12 nếu cần; xác minh camera phần cứng chỉ nếu được mở lại và có phê duyệt flash riêng; hoàn thiện báo cáo, slide, demo walkthrough và evidence matrix. Chỉ sau review an toàn và phê duyệt riêng mới kiểm thử ESP32-CAM hoặc bench pump/relay. Không áp dụng live migrations không được duyệt.
## 13. Kết luận

Smart Farm Mini có nền tảng telemetry monitoring, lưu trữ lịch sử, dashboard realtime và cảnh báo đã được kiểm thử/vận hành trong các checkpoint trước. Phase 3 bổ sung authenticated Browser runtime evidence cho phần mềm trên dữ liệu synthetic; không thay thế kiểm thử sensor realtime. Camera software MVP có API/UI evidence bằng synthetic provider; Screen Capture authenticated HTTP E2E PASS trên disposable fixture, còn Browser native acceptance BLOCKED. Physical ESP32-CAM DEFERRED/NOT VERIFIED. Manual irrigation workflow và safety evaluator có regression evidence nhưng các command flags hiện tắt. Candidate có source và isolated runtime evidence cho automatic evaluation history ở chế độ dry-run; worker mặc định tắt. Soil calibration, camera vật lý, automatic irrigation với sensor thật và actuator operation chưa xác minh. Vì vậy bản demo hiện có thể trình diễn telemetry/software có điều kiện; không mô tả Screen Capture là footage ESP32 hoặc pump/relay/automatic watering là chức năng vật lý đã hoàn tất.
## 14. Sơ đồ bổ sung theo source tích hợp

### Bộ sơ đồ SVG đã render

Các tệp SVG độc lập bên dưới có thể chèn trực tiếp vào DOCX/PDF và phóng to không vỡ nét. Đây là sơ đồ kiến trúc phần mềm, không phải wiring diagram phần cứng.

- [Kiến trúc hệ thống](phase4-diagrams/architecture.svg)
- [ERD khái quát](phase4-diagrams/erd.svg)
- [Trình tự MQTT telemetry](phase4-diagrams/mqtt-telemetry-sequence.svg)
- [Trình tự yêu cầu camera](phase4-diagrams/camera-sequence.svg)
- [State machine an toàn tưới](phase4-diagrams/irrigation-safety-state.svg)
- [Luồng automatic irrigation dry-run](phase4-diagrams/automatic-irrigation-dry-run.svg)

Traceability chi tiết giữa yêu cầu, implementation, evidence và giới hạn nằm trong [Phase 4 Requirement and Evidence Traceability](phase4-evidence-traceability.md). Phase 4 host tests, PlatformIO build và clone rehearsal được tổng hợp trong `.ai/PHASE4_HOST_CPP_TEST_REPORT.md` và `.ai/PHASE4_LIVE_DB_REHEARSAL_REPORT.md`; chúng không phải kiểm chứng phần cứng. Rehearsal Phase 5 trên clone disposable đạt đủ 12 migration records và DBCC CHECKDB PASS. `SmartFarmMiniDb` không được thay đổi; không suy diễn rehearsal clone thành live migration.

Các sơ đồ dưới đây mô tả software path hiện có. Camera provider có thể synthetic; phần actuator/automatic evaluation chưa được xác minh vật lý. Sơ đồ không hàm ý các cờ điều khiển đang bật.

### 14.1 Use case

~~~mermaid
flowchart LR
  User[Người dùng đã xác thực]
  Node[ESP32 telemetry node]
  CamProvider[Camera provider riêng tư / synthetic khi Testing]
  subgraph SF[Smart Farm Mini]
    Auth((Đăng nhập / quản lý phiên))
    Devices((Quản lý thiết bị thuộc owner))
    Monitor((Dashboard và trạng thái realtime))
    Sensors((Xem readings / lịch sử / tổng hợp))
    Alerts((Xem / xác nhận alerts))
    Camera((Quản lý camera / status / snapshot))
    Rules((Cấu hình irrigation rule))
    Manual((Yêu cầu tưới thủ công bounded))
  end
  User --> Auth
  User --> Devices
  User --> Monitor
  User --> Sensors
  User --> Alerts
  User --> Camera
  User --> Rules
  User --> Manual
  Node --> Monitor
  CamProvider --> Camera
  Manual -. "đang khóa ở cấu hình demo" .-> Disabled[Command creation/dispatch disabled]
~~~

### 14.2 Luồng MQTT và telemetry

~~~mermaid
sequenceDiagram
  participant ESP as ESP32
  participant Broker as MQTT broker
  participant API as SmartFarm.WebAPI
  participant SQL as SQL Server
  participant Hub as SignalR
  participant FE as React Dashboard
  ESP->>Broker: PUBLISH smartfarm/device/{deviceCode}/telemetry, QoS 1
  Broker-->>ESP: PUBACK (broker nhận message)
  Broker->>API: Forward tới telemetry subscription
  API->>API: Validate topic, device identity và JSON
  API->>SQL: Persist SensorReading khi hợp lệ
  API-->>Hub: Emit telemetry/status update
  Hub-->>FE: Realtime event cho owner
  Note over ESP,Broker: PUBACK chỉ xác nhận giao nhận tới broker
  Note over API,FE: Persistence/SignalR phải được xác minh riêng
~~~

### 14.3 Camera status, stream và snapshot

~~~mermaid
sequenceDiagram
  actor User
  participant FE as React
  participant API as CamerasController / CameraService
  participant DB as SQL metadata
  participant Registry as Provider registry
  participant Provider as Camera provider (private IP hoặc synthetic)
  participant Store as Private snapshot storage
  participant Plant as Local plant illustration page (inline SVG, no network)
  participant Screen as Browser Screen Capture (user-selected)
  User->>FE: Request camera/status/stream/snapshot
  FE->>API: Authenticated request + camera ID
  API->>DB: Check owner scope / enabled state
  DB-->>API: Camera metadata/provider key
  API->>Registry: Resolve allowlisted provider key
  Registry->>Provider: Bounded private HTTP operation
  Provider-->>API: Status, JPEG bytes hoặc bounded MJPEG
  alt Snapshot
    API->>Store: Save generated JPEG privately
    API->>DB: Save snapshot metadata
  end
  API-->>FE: Status, JPEG or stream
  opt Screen Capture demo — independent software-only path
    User->>Plant: Open local HTML plant scene (no network dependency)
    User->>FE: Select the local browser tab via getDisplayMedia (no audio)
    FE->>FE: Preview selected source; capture one JPEG
    FE->>API: Authenticated JPEG upload for demo snapshot
    API->>Store: Save uploaded JPEG privately
    API->>DB: Save snapshot metadata and capture source
    Note over Plant,API: Illustrative content only; not ESP32 footage or telemetry; no camera online-status change
  end
  Note over Provider,API: No arbitrary browser-supplied provider URL
~~~

### 14.4 Manual irrigation software sequence

~~~mermaid
sequenceDiagram
  actor Owner
  participant UI as Irrigation UI
  participant API as Authenticated API
  participant Safety as Manual safety evaluator
  participant DB as SQL command/session
  participant Dispatcher as MQTT dispatcher
  participant Broker as MQTT broker
  participant Device as ESP32
  Owner->>UI: Start/Stop request + idempotency key
  UI->>API: Owner-scoped bounded request
  API->>API: Check owner/device and feature flags
  alt Demo flags disabled (current default)
    API-->>UI: Reject; no DeviceCommand row
  else Explicitly enabled and all gates pass
    API->>Safety: Check online/fresh telemetry/water/duration/session
    Safety-->>API: Eligible or blocked with reason
    alt Eligible
      API->>DB: Persist pending session + correlated command transactionally
      API-->>UI: Accepted/Pending, physical execution unconfirmed
      Dispatcher->>DB: Claim command lease only if dispatch is enabled
      Dispatcher->>Broker: Publish only if dispatch is enabled
      Broker->>Device: Deliver command
      Device-->>Broker: Report / ACK
      Broker-->>API: ACK callback only if configured
      API->>DB: Persist timely status after expiry validation
      Note over Dispatcher: Live dispatch is disabled in the current demo
    else Blocked
      API-->>UI: Structured safety error
    end
  end
  Note over Owner,DB: ACK/Completed status is not independent physical verification
~~~

### 14.5 Automatic irrigation dry-run decision flow

~~~mermaid
flowchart TD
  Start[Bounded evaluation request] --> Flag{Automatic mode and rule enabled?}
  Flag -- no --> Disabled[Disabled / no action]
  Flag -- yes --> Device{Device active, online, heartbeat fresh?}
  Device -- no --> Blocked[Blocked with reason]
  Device -- yes --> Water{Fresh WaterLevel is binary 100?}
  Water -- no --> Blocked
  Water -- yes --> Soil{Fresh calibrated SoilMoisture after effective time?}
  Soil -- no --> Blocked
  Soil -- yes --> Session{No active/manual-stop session and cooldown passed?}
  Session -- no --> Blocked
  Session -- yes --> Threshold{Moisture <= start threshold?}
  Threshold -- no --> NoAction[No action]
  Threshold -- yes --> Decision[WouldStart with bounded duration]
  Decision --> Dry[IsDryRun=true; CommandCreated=false]
  Note[Source includes opt-in bounded worker, history API/UI; worker defaults OFF and remains dry-run only. Runtime evidence is isolated synthetic data, not physical acceptance.]:::warn
  Dry -.-> Note
  classDef warn fill:#fff3cd,stroke:#b58100,color:#222
~~~

### 14.6 Irrigation safety state machine

~~~mermaid
stateDiagram-v2
  [*] --> Disabled: default / command flags off
  Disabled --> Rejected: request while disabled
  Disabled --> StartPending: enabled by explicit configuration + safety gates
  StartPending --> InProgress: device reports Running before expiry
  StartPending --> ReconciliationRequired: expiry or ambiguous state
  InProgress --> StopPending: owner Stop / safety Stop request
  StopPending --> Stopped: timely device report confirms stop
  StopPending --> ReconciliationRequired: expiry or missing confirmation
  ReconciliationRequired --> ReconciliationRequired: block new commands until status is reconciled
  InProgress --> Completed: timely device-reported Completed
  InProgress --> Failed: explicit device failure
  Stopped --> [*]
  Completed --> [*]
  Failed --> [*]
~~~

### 14.7 Deployment view

~~~mermaid
flowchart TB
  Browser[Browser on trusted local network]
  FE[React SPA / Vite or static host]
  API[ASP.NET Core WebAPI]
  SQL[(SQL Server / LocalDB)]
  Broker[MQTT broker / EMQX]
  ESP[ESP32 telemetry node]
  CAM[ESP32-CAM or synthetic Testing provider]
  Browser -->|HTTPS/HTTP per local profile| FE
  FE -->|REST + SignalR| API
  API --> SQL
  ESP -->|MQTT TLS in cloud deployment| Broker
  Broker -->|Telemetry subscription| API
  API -->|Owner-scoped private HTTP| CAM
  Note[No public camera port; actuator dispatch disabled in demo]
  API -.-> Note
~~~
## Phụ lục — ảnh cần chụp

- [HÌNH 1 — Sơ đồ phần cứng thật và pin mapping đã kiểm tra]
- [HÌNH 2 — Dashboard telemetry thật; che dữ liệu cá nhân cần thiết]
- [HÌNH 3 — Sensors history/aggregate]
- [HÌNH 4 — Alerts list/summary]
- [HÌNH 5 — Camera UI; synthetic provider hoặc Browser Screen Capture phải gắn nhãn rõ; không gọi ảnh là ESP32 footage]
- [HÌNH 6 — Test/CI results]
- [HÌNH 7 — ESP32-CAM board/stream thật; DEFERRED/NOT VERIFIED, chỉ bổ sung sau hardware verification]

## Tài liệu tham khảo

1. OASIS. *MQTT Version 3.1.1*, mục 3.3.4 và 4.3.2 về PUBLISH QoS 1/PUBACK. https://docs.oasis-open.org/mqtt/mqtt/v3.1.1/mqtt-v3.1.1.html
2. Microsoft Learn. *Migrations Overview - EF Core*. https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/
3. Microsoft Learn. *Overview of ASP.NET Core SignalR*. https://learn.microsoft.com/en-us/aspnet/core/signalr/introduction
4. Espressif Systems. *GPIO & RTC GPIO - ESP32* và *Analog to Digital Converter (ADC) - ESP32*. https://docs.espressif.com/projects/esp-idf/en/stable/esp32/api-reference/peripherals/gpio.html ; https://docs.espressif.com/projects/esp-idf/en/stable/esp32/api-reference/peripherals/adc.html

Ngày truy cập tài liệu trực tuyến: 08/12/2026. Yêu cầu định dạng trích dẫn cụ thể cần được đối chiếu với rubric của cơ sở đào tạo.
