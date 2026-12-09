# Smart Farm Mini — Phase 7 Final Acceptance

**Ngày kiểm thử source:** 08/12/2026; **đóng release:** 09/12/2026 (Asia/Saigon)
**Nhánh:** `integration/deadline-delivery`
**Tested source:** `f2afda4a6621c06f1492e6bcbcd6954a62121000`
**HEAD trước final Phase 7 commit:** `238ee84191f05db2a01c7a82bf4688bdbb63e99` (Phase 6 report only). Source code không đổi so với tested source.

## Kết quả tổng hợp

| Hạng mục | Trạng thái | Bằng chứng |
|---|---|---|
| Demo startup/shutdown scripts | **PASS sau hotfix** | PowerShell 5.1 parse pass. Launcher chờ đủ health conditions; bỏ cờ Vite 8 `--cacheDir` không hợp lệ và shutdown ghi manifest được trên PowerShell 5.1. Shutdown chỉ dừng process khớp PID/start time/command line trong manifest. |
| Startup / shutdown / restart | **PASS** | Launcher khởi động Backend/Frontend/plant source và health/HTTP preflight đạt. Shutdown dừng đúng 3 process trong manifest và giải phóng ba cổng. Khởi động lần hai thành công; runtime hiện đang chạy. |
| Demo DB identity/runtime | **PASS** | `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38`, Ready; 12 migrations; MQTT TLS 8883 Connected; telemetry SUBACK GrantedQoS1. |
| Physical telemetry | **PASS — đã xác minh lại sau khi ESP32 reconnect (09/12/2026)** | Trạng thái Offline và dữ liệu cũ trong lần đóng trước đã được thay bằng chuỗi telemetry mới trong mục “Post-reconnect acceptance” bên dưới. |
| CSV export | **PASS** | Browser tải 646 AirTemperature rows; header `timestampUtc,value,minValue,maxValue,sampleCount,unit`; 646/646 bộ timestamp/value/unit khớp truy vấn SQL chỉ đọc. Soil export bị tắt khi chưa hiệu chuẩn. |
| Screen Capture lifecycle | **PASS có giới hạn** | Operator chọn plant-demo tab trong native picker; preview hiện. Một ảnh demo được upload và hiện trong gallery; database clone có 4 snapshot `SCREEN_CAPTURE`. Sau Stop: `video.srcObject=null`, không còn track và UI inactive. Nguồn là minh họa local, không phải ESP32-CAM. |
| Synthetic vs physical camera | **PASS phân biệt** | Camera provider synthetic, Offline, không gắn device; không có claim về ESP32-CAM vật lý. |
| Irrigation | **PASS — dry-run only** | Một evaluation bị Blocked bởi soil calibration/stale input; `IsDryRun=1`, `CommandCreated=0`; rule test đã tắt. |
| Command safety | **PASS** | Health: creation=false, dispatch=false, ACK subscription=false. Năm command lịch sử vẫn Pending; không tạo/publish command mới. |
| Migration clone rehearsal | **PASS** | Restored disposable clone có 12 migration records; second update no-op; no model drift; DBCC and business data preservation passed theo rehearsal QA. Live `SmartFarmMiniDb` không được truy cập/ghi trong Phase 7. |
| Regression | **PASS** | Backend 332 passed / 27 skipped / 0 failed. Frontend 157/157; typecheck/build pass. SQL integration tests isolated fixture/rehearsal passed in prior evidence; không chạy lại vì source không đổi. |
| Browser smoke sau clean start | **PASS có giới hạn** | Browser MCP tạo tài khoản QA chỉ trong clone, đăng nhập mới, `GET /api/Auth/me` 200, Dashboard render, logout và protected route redirect. Tài khoản mới không sở hữu thiết bị; device/CSV smoke đã chạy trên phiên chủ thiết bị trước đó. |
| Native tests / independent QA | **PASS — 2 lần chạy độc lập trong Phase 7** | Developer và QA đều build/run `actuator_safety_core_tests` và `command_protocol_tests` bằng MSVC 19.44.35230.0 x64; cả 4 compile và 4 executable exit code 0. Mỗi lần build phát sinh 6 và 3 cảnh báo C4996 `strcpy`; không có TRX/stdout logs được giữ. |
| Token/credential incident | **BLOCKED — chưa thể đóng** | Không xác định được chắc chắn tài khoản test bị lộ từ bằng chứng hiện có; không reset tài khoản khác để tránh tác động nhầm. API đổi mật khẩu yêu cầu mật khẩu hiện tại; không có endpoint reset hoặc revoke-all. Chính sách JWT 15 phút/zero clock skew không xác minh được `exp` hay invalidation của token cụ thể đã lộ. Candidate scan ghi ở báo cáo đóng gói, không tiết lộ giá trị. |
| Academic PDF/presentation | **PASS sau khi render và kiểm tra** | Final DOCX/PDF và deck PDF được tạo tại `output/`; page count/visual inspection ghi trong deliverables. Placeholder danh tính học thuật vẫn giữ theo yêu cầu. |
| Demo video | **NOT CREATED** | Có kịch bản 7 phút và operator recording procedure; không tạo video file. |
| Live migration / PR | **NOT RUN / NOT PUBLISHED** | Tạo approval request #8–#12, không migration thật. Không push, PR hoặc CI mới. |

## Snapshot dữ liệu và an toàn

- Backend health thực đọc: database Ready, đúng clone; MQTT Connected qua TLS 8883; telemetry topic `smartfarm/device/FARM-ESP32-001/telemetry` GrantedQoS1; telemetryReady true; mọi command flags false.
- SQL chỉ query database clone. Bảng `DeviceCommands` có 5 bản ghi Status `1` (Pending), không tăng; `CameraSnapshots` có 4 `SCREEN_CAPTURE` rows sau lần capture được duyệt. Clone có đúng 12 migration records.
- **Lịch sử trước reconnect:** ở lần đóng release ban đầu, device `IsOnline=0`, LastSeen `2026-12-08T15:18:24Z`; các reading khi đó là lịch sử. Trạng thái này đã được thay thế bởi nghiệm thu phục hồi ngày 09/12 trong mục cuối báo cáo.
- Browser MCP xác nhận Device Detail theo phiên chủ thiết bị; account QA mới đã đăng nhập thành công nhưng không sở hữu device. Không dùng empty dashboard của account QA làm bằng chứng cho device telemetry.
- Fresh CSV download có 646 dòng AirTemperature; truy vấn SQL clone read-only có 646 dòng tương ứng và 0 tuple timestamp/value/unit sai khác.
- Không vào `SmartFarmMiniDb`, database E2E cũ hoặc database khác; không chạy migration, publish MQTT command, flash firmware, vận hành actuator hoặc xóa dữ liệu.
- Không vào `SmartFarmMiniDb`, database E2E cũ hoặc database khác; không chạy migration, publish MQTT command, flash firmware, vận hành actuator hoặc xóa dữ liệu.

## Remaining blockers / limitations

1. **Trạng thái sau nghiệm thu:** telemetry recovery đã PASS ngày 09/12. Một lần kiểm tra SQL sau đó trong phiên đóng gói trả `IsOnline=0`, LastSeen `2026-12-09T07:11:18.2873217Z`; cần preflight lại trước khi trình diễn live và dùng fallback đã lưu nếu thiết bị chưa reconnect.
2. Security closure chưa xác minh: tài khoản bị ảnh hưởng chưa được định danh; token cụ thể chưa thể kiểm tra/invalidate; cần operator đổi mật khẩu đúng tài khoản qua luồng được hỗ trợ.
3. Google OAuth vẫn 403 do origin allow-list; email/password login là luồng demo đã qua acceptance trước đó.
4. Browser console ghi nhận Google Identity/FedCM 403 và `ERR_FAILED` cho một tài nguyên ngoài; không chặn luồng email/password, dashboard hoặc CSV.
5. Physical ESP32-CAM, calibrated SoilMoisture, WaterTemperature, physical pump/relay và automatic irrigation chưa được xác minh. `ACTUATOR_CONTROL: NO-GO`.
6. Migration `SmartFarmMiniDb` #8–#12 chỉ có bản yêu cầu phê duyệt; hiện trạng live phải đọc lại tại maintenance window trước khi triển khai.
7. Không có video file; có speaker script và hướng dẫn quay.

## Deliverables

- Reproducible startup/shutdown: `.ai/Start_Phase7_Demo.ps1`, `.ai/Stop_Phase7_Demo.ps1`
- Migration approval request: `.ai/SMARTFARM_PHASE7_LIVE_MIGRATION_APPROVAL_REQUEST.md`
- Academic report: `output/docx/SmartFarmMini_Academic_Report_FINAL.docx`, `output/pdf/SmartFarmMini_Academic_Report_FINAL.pdf`
- Presentation: `docs/phase7-final-presentation.html`, `output/pdf/SmartFarmMini_Final_Presentation.pdf`
- Architecture/ERD: `docs/phase7-architecture-and-erd.md`
- Traceability/test summary/demo script: `docs/phase7-requirement-traceability.md`, `docs/phase7-test-summary.md`, `docs/phase7-speaker-script.md`, `docs/phase7-demo-guide.md`
- Screenshots: recovery Dashboard/Device Detail and later Offline status in `docs/demo-evidence/phase7-telemetry-recovered-dashboard-20261209.jpg`, `phase7-telemetry-recovered-device-detail-20261209.jpg`, and `phase7-device-detail-offline-closeout-20261209.jpg`; earlier gallery evidence remains `phase7-camera-gallery.jpg`.
- Visual render review of refreshed package: academic report 19 US Letter pages and presentation 10 slides (1280×720 source; 13.333×7.5 in PDF). Root reviewed contact sheets for every page/slide. Independent QA reviewed the previous 24-page report/deck revision; the refreshed documentation artifacts were not independently rerun.

## Final verdict

- `DEMO_READY`: **GO** cho demo telemetry-only và Screen Capture synthetic đã thống nhất — thiết bị đã reconnect và luồng telemetry được xác minh end-to-end. Không bao gồm ESP32-CAM vật lý hay điều khiển actuator.
- `LIVE_MIGRATION`: **NOT RUN; separate approval required**.
- `REMOTE_PR_AND_CI`: **NOT PUBLISHED / NOT RUN**.
- `SECURITY_CLOSURE`: **BLOCKED — account identity/password rotation not verified**.
- `TOKEN_SPECIFIC_EXPIRY`: **NOT VERIFIED**.
- `AUTOMATIC_IRRIGATION`: **DRY-RUN ONLY**.
- `ACK_SUBSCRIPTION`: **DISABLED**.
- `COMMAND_CREATION` / `COMMAND_DISPATCH`: **DISABLED**.
- `PHYSICAL_ESP32_CAM`: **DEFERRED / NOT VERIFIED**.
- `ACTUATOR_CONTROL`: **NO-GO**.

## Release closure — 09/12/2026

- Clean start, shutdown, và lần restart tiếp theo đều được chạy bằng Windows PowerShell 5.1. Shutdown dừng đúng ba tiến trình trong manifest; cổng 5218/5173/5293 được xác nhận free trước lần restart cuối. Runtime hiện đang chạy và health Ready.
- Hai lỗi startup và một lỗi shutdown được sửa tối thiểu trên launcher: health polling đợi đến khi mọi guard đạt; bỏ tùy chọn Vite `--cacheDir` không hợp lệ; thêm các property mới vào manifest đúng cách trên PowerShell 5.1.
- Final health: clone chính xác, 12 migration records, TLS 8883, MQTT Connected, GrantedQoS1, đúng telemetry topic; command creation/dispatch/ACK false. `ASPNETCORE_TEMP` và private snapshot storage ở D:. Automatic irrigation được cấu hình dry-run only.
- Browser MCP smoke tại lần đóng đầu: fresh test account đăng ký/đăng nhập, `/api/Auth/me` 200, Dashboard render, logout và protected-route redirect. Phiên owner lúc đó thấy device Offline/stale; đây là historical pre-reconnect snapshot. CSV 646/646 khớp SQL. Screen Capture tab preview, upload/gallery và Stop cleanup được kiểm tra; stream không còn gắn vào video sau Stop.
- Historical first-closeout SQL snapshot: lần cuối `2026-12-08T15:18:24Z`, `IsOnline=0`. Trạng thái này được thay thế bởi post-reconnect recovery acceptance bên dưới; lần đọc muộn hơn trong ngày 09/12 lại thấy Offline, LastSeen `2026-12-09T07:11:18.2873217Z`. Camera vật lý, soil calibration và actuator vẫn chưa xác minh.
- Secret scan candidate diff không tìm thấy JWT/private key/literal credential assignment. JWT cụ thể đã lộ chưa được decode hoặc individually invalidated. Browser autofill đưa một test password vào snapshot output; trường đã xóa và mật khẩu không dùng lại. Rotate mật khẩu tài khoản test nếu tài khoản còn được giữ.
- Không push/PR/CI. Cần một phê duyệt gộp cho thao tác xuất bản từ xa.

## Post-reconnect telemetry acceptance — 09/12/2026

- Operator báo `FARM-ESP32-001` đã reconnect. Kiểm tra health cuối: `Ready`; database đúng `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38`; MQTT Connected qua TLS/8883; topic `smartfarm/device/FARM-ESP32-001/telemetry` có `GrantedQoS1`; telemetry readiness true; command creation, dispatch và ACK subscription đều false.
- SQL read-only trên đúng database clone ghi nhận `IsOnline=1`. Ba mẫu liên tiếp trong thời gian lấy mẫu: LastSeen `06:52:01.6889962Z`, `06:52:11.9867020Z`, `06:52:22.3363182Z`; mỗi mẫu mới cách khoảng 10 giây và có reading AirTemperature, AirHumidity, WaterLevel với `ReceivedAtUtc` tăng dần.
- Hậu kiểm mới nhất: LastSeen `07:00:02.2086581Z`; SQL có AirTemperature `25.00 °C`, AirHumidity `62.40%`, WaterLevel `100.00%`, cùng chu kỳ `RecordedAtUtc=07:00:01Z`. REST `GET /api/devices/{deviceId}/sensors/latest` trả HTTP 200 và cùng bộ giá trị ở chu kỳ ngay trước đó (`06:59:51Z`): `25.0 °C`, `62.4%`, `100%`.
- Browser MCP hiển thị Sensors `Online` và “Thời gian thực”. Không reload trang, AirHumidity đổi từ `61.3%` sang `61.4%` sau 12 giây trong khi SignalR đã Connected. Dashboard tiếp tục cập nhật lên `25.1 °C`, `61.6%`, “Đủ nước”; Device Detail hiển thị `Online (MQTT)` và Last Seen `13:58:52 9/12/2026`.
- Screenshot Browser MCP đã lưu, không có trường đăng nhập hay credential: [Dashboard sau reconnect](../docs/demo-evidence/phase7-telemetry-recovered-dashboard-20261209.jpg), [Device Detail sau reconnect](../docs/demo-evidence/phase7-telemetry-recovered-device-detail-20261209.jpg).
- **Security closure vẫn BLOCKED:** không có bằng chứng tài khoản test có mật khẩu từng lộ đã được đổi; token đã lộ chưa được xác minh individually invalidated. JWT policy có lifetime 15 phút, nhưng không dùng policy đó làm bằng chứng xác minh token cụ thể. Không xuất bản từ xa cho đến khi hoàn tất xử lý credential và được duyệt publish.
- **Final scope verdict:** `DEMO_READY=GO` cho telemetry-only + Screen Capture dùng plant demo tổng hợp; `PHYSICAL_CAMERA=NOT VERIFIED`; `SOIL_CALIBRATION=NOT VERIFIED`; `ACTUATOR_CONTROL=NO-GO`; `AUTOMATIC_IRRIGATION=DRY-RUN ONLY`. Không migration, không MQTT command và không thao tác relay/bơm.
- **Lưu ý runtime hiện thời:** nghiệm thu phục hồi đã đạt với ba chu kỳ liên tiếp và đối chiếu MQTT/SQL/REST/Dashboard. SQL/Browser sau đó thấy Offline (LastSeen `2026-12-09T07:11:18.2873217Z`); operator xác nhận điện thoại cấp mạng/hotspot đã hết pin làm mất kết nối. Đây là nguyên nhân do operator cung cấp; chúng tôi chưa đo độc lập trạng thái pin hoặc đường truyền. `DEMO_READY=GO` áp dụng cho phạm vi đã nghiệm thu và Screen Capture; xác nhận Online ngay trước khi trình diễn live.
- **Security closure:** chưa hoàn tất. Không push/PR cho đến khi đúng test account được xác định, mật khẩu được đổi bằng cơ chế được hỗ trợ và operator xác nhận; token cụ thể vẫn không thể được xác minh bởi không còn token gốc.
