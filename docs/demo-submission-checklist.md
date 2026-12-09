# SMART FARM MINI — DEMO & SUBMISSION CHECKLIST

**Cập nhật:** 09/12/2026
**Mục đích:** Chuẩn bị demo telemetry-only và hoàn thiện báo cáo học thuật. Cập nhật status theo bằng chứng cuối trước ngày nộp.

> **Release closure Phase 7 (09/12/2026):** Gói nộp cuối là `output/docx/SmartFarmMini_Academic_Report_FINAL.docx`, `output/pdf/SmartFarmMini_Academic_Report_FINAL.pdf`, `output/pdf/SmartFarmMini_Final_Presentation.pdf` và nguồn HTML. Các nhận xét cũ bên dưới về DOCX chưa render hoặc Browser picker còn BLOCKED thuộc các vòng Phase 4/5 trước đó và đã được thay thế bởi kết quả Phase 7. Browser Screen Capture software PASS; ESP32-CAM vật lý vẫn NOT VERIFIED. Launcher clean start/shutdown/restart PASS; thiết bị telemetry hiện Offline nên readings trên dashboard là dữ liệu lịch sử. Trường học thuật vẫn là placeholder theo yêu cầu operator.

## 1. Presentation outline

### Tệp trình bày hiện có

- Báo cáo học thuật Markdown: `docs/project-report-draft.md` (đầy đủ nội dung draft; còn placeholder thông tin sinh viên/trường và cần rà theo rubric).
- Slide Phase 4 đã xác minh, được giữ nguyên: `docs/phase4-presentation.html` và `output/pdf/SmartFarmMini_Phase4_Presentation_FINAL.pdf`.
- Slide HTML 9 trang: `docs/phase5-presentation.html`; kịch bản 7 phút: `docs/phase5-speaker-script.md`; outline/evidence notes: `docs/phase4-presentation-outline.md`. Plant source local: `docs/demo-assets/screen-capture-plant-demo.html`; HTTP E2E PASS, Browser picker/preview/gallery acceptance BLOCKED.
- PDF trình chiếu 9 slide và PDF Phase 5 final acceptance report đã render/kiểm tra trực quan. DOCX học thuật được cập nhật nội dung nhưng chưa render; academic-report PDF review cũ chưa đồng bộ và không dùng làm bản nộp cuối. PDF Phase 4 giữ nguyên; Phase 5 DRAFT PDF cũ không dùng.
- DOCX học thuật đã được cập nhật trạng thái migration #8–#12 và Browser E2E nhưng chưa thể render từng trang do không có Word/LibreOffice. Bản PDF riêng của Phase 5 acceptance và slide deck đã được render từ HTML và kiểm tra bằng ảnh trang. Kiểm tra DOCX qua Word theo mẫu trước khi nộp.
- Không có `python-pptx`, PowerPoint, Pandoc hoặc LibreOffice; HTML là nguồn slide có thể chỉnh sửa, PDF là bản trình chiếu đã render. Không tạo PPTX.
- Sáu sơ đồ SVG: `docs/phase4-diagrams/`; requirement/evidence matrix: `docs/phase4-evidence-traceability.md`.
- Không có wiring diagram vì chưa xác minh pinout/relay wiring. Không mô tả camera vật lý, soil calibration hoặc actuator như đã nghiệm thu.

1. Đề tài, vấn đề và mục tiêu.
2. Scope: telemetry monitoring, dashboard, lịch sử/cảnh báo; phân biệt phần đã xác minh và phần pending.
3. Kiến trúc: ESP32 → MQTT broker → ASP.NET Core → SQL Server → REST/SignalR → React.
4. Hardware demo: ESP32 DevKit, DHT11, phao, YL-69 raw ADC; nêu soil chưa hiệu chuẩn, WaterTemperature chưa có phần cứng.
5. Backend/database: Clean Architecture, auth/owner scope, telemetry persistence, aggregate/alerts.
6. Giao diện: Login, Dashboard, Devices, Sensors, Alerts và camera synthetic đã có authenticated Browser MCP evidence trên fixture; gắn nhãn rõ, không trình bày là hardware.
7. MQTT/SignalR: topic/payload, QoS 1 và realtime.
8. Camera software: private provider proxy, synthetic snapshots và Browser Screen Capture do người dùng chọn; Screen Capture chỉ là demo software-only, không phải ESP32 footage. HTTP upload E2E PASS trên disposable runtime; Browser native-picker acceptance còn BLOCKED.
9. Irrigation: rule/log/command software hiện có; pump controls disabled; physical control NO-GO.
10. Test results, giới hạn, hướng phát triển và kết luận.

## 2. Demo walkthrough — telemetry-only, 7 phút

Speaker notes chi tiết 9 slide, tổng thời lượng 7 phút, nằm trong `docs/phase4-presentation-outline.md` và đồng bộ với HTML Phase 5. PDF Phase 5 phải được render lại từ HTML sau thay đổi; không thay PDF Phase 4 đã lưu.

| Thời gian | Nội dung | Câu nhấn mạnh |
|---|---|---|
| 0:00–0:45 | Giới thiệu bài toán và mục tiêu | Đây là hệ thống giám sát telemetry IoT; không trình bày điều khiển vật lý là đã hoạt động. |
| 0:45–1:30 | Kiến trúc end-to-end | ESP32 → MQTT → Backend → SQL → REST/SignalR → React. |
| 1:30–2:30 | Login, Dashboard, device | Chỉ đăng nhập bằng tài khoản demo; che credentials. Nêu DeviceCode, trạng thái và timestamp. |
| 2:30–3:30 | Sensor readings/history | AirTemperature/AirHumidity và WaterLevel nhị phân; SoilMoisture chưa hiệu chuẩn. |
| 3:30–4:15 | Realtime và persistence | Chờ một telemetry cycle thật, chỉ nói realtime nếu quan sát được; refresh chứng minh dữ liệu đã lưu. |
| 4:15–5:00 | Alerts | Mở alerts hiện có; không tạo fake alert. Nêu resolution/recovery theo dữ liệu thật. |
| 5:00–5:45 | Camera software | Dùng synthetic test provider/ảnh fixture có nhãn. Có thể trình bày Screen Capture khi Browser QA xác nhận; nguồn do người dùng chọn trong Chrome, chỉ upload JPEG demo, không phải camera ESP32 hoặc continuous stream. |
| 5:45–6:30 | Irrigation software safety | Có thể trình bày dry-run evaluation/history bằng dữ liệu test có nhãn; worker/control mặc định tắt, không bấm Start/Stop và không tạo command. Giải thích physical watering chưa xác minh. |
| 6:30–7:00 | Hạn chế và kết luận | Soil calibration, camera vật lý, automatic evaluation trên sensor thật và actuator chưa được nghiệm thu; ACTUATOR_CONTROL NO-GO. |

### Trước demo

- [ ] Xác nhận branch/commit và service đúng môi trường.
- [ ] Kiểm tra Backend health: database identity, MQTT/subscription nếu telemetry demo, command creation/dispatch false, ACK subscription off.
- [ ] Xác nhận Frontend gọi đúng Backend.
- [ ] Mở Serial Monitor chỉ để quan sát telemetry; không paste secrets.
- [ ] Không gửi MQTT command; không click Start/Stop; không điều khiển relay/bơm.
- [ ] Synthetic camera/evaluation data, nếu có, phải được nhận diện là dữ liệu test/dry-run.
- [ ] Chuẩn bị screenshot/log fallback đã rà soát privacy và secrets.
## 3. Screenshot/evidence checklist

- [ ] Ảnh wiring thật và pin mapping đã kiểm tra.
- [ ] Serial telemetry đã lọc thông tin cá nhân; không có config/password/token.
- [ ] Backend health output chỉ giữ database identity và safe flags.
- [ ] Dashboard và sensor timestamps.
- [ ] Sensors history/aggregate chart.
- [ ] Alerts list/summary/filter.
- [x] Camera list/detail đã được kiểm tra bằng Browser MCP với nhãn synthetic/test rõ; physical ESP32-CAM DEFERRED / NOT VERIFIED.
- [ ] Screen Capture demo: HTTP upload/validation/ownership/gallery/image endpoints đã E2E PASS trên disposable runtime. Browser MCP chưa hoàn tất native picker/preview/capture UI/reload gallery/track cleanup; status BLOCKED, không báo Browser PASS. Plant page dùng ảnh AI-generated local, no network/no telemetry.
- [ ] Test summary/CI và SQL fixture evidence, không kèm dữ liệu cá nhân.
- [ ] Mỗi ảnh ghi ngày giờ, source revision, test environment và người xác nhận.
- [ ] Không đưa JWT, refresh token, credentials, private camera image hay database backup vào Git/report.

## 4. Test evidence matrix

| Hạng mục | Trạng thái gần nhất | Evidence cần gắn | Ghi chú |
|---|---|---|---|
| Auth/protected routes | Phase 3 Browser MCP PASS trên fixture: đăng ký, fresh login, dashboard session sau refresh, logout/protected redirect | `.ai/SMARTFARM_DEADLINE_DELIVERY_PHASE3_REPORT.md`; dashboard screenshot | Không quay password/token. |
| DHT11/float telemetry | HIL PASS tại Sprint 4 checkpoint | Serial + broker/backend/SQL/UI timestamps | Không nói đã chạy lại Sprint 5. |
| Soil calibration | NOT VERIFIED | ADC khô và đất ẩm đo thực tế | Ngâm probe trong nước không thay hiệu chuẩn đất. |
| WaterTemperature | NOT IMPLEMENTED trong demo hardware | BOM + source | Không trình bày số giả lập là sensor thật. |
| History/aggregation | PASS theo Sprint 4 evidence | API/SQL comparison + UI | Nêu giới hạn range và UTC semantics. |
| Alerts | PASS theo Sprint 4 evidence | worker logs + SQL/UI | Ghi rõ source revision. |
| Camera API/UI | Phase 3 Browser MCP PASS cho UI và synthetic provider; snapshot/preview và stream một frame đã quan sát | `.ai/SMARTFARM_DEADLINE_DELIVERY_PHASE3_REPORT.md`; camera screenshot | Không tương đương camera vật lý hay continuous stream. |
| Browser Screen Capture demo | HTTP E2E PASS trên disposable runtime; native Browser MCP acceptance BLOCKED | `ScreenCaptureDemo.tsx`, `docs/demo-assets/screen-capture-plant-demo.html` và test tương ứng sau khi QA chạy; cần screenshot không chứa dữ liệu nhạy cảm | Plant page dùng ảnh AI-generated lưu cục bộ, local clock/elapsed, không gọi mạng/không có telemetry. Người dùng chủ động chọn tab qua `getDisplayMedia`; preview và JPEG upload là demo software-only, không được gọi là ESP32-CAM footage/status. |
| Camera SQL migration | PASS trên disposable DB | isolated fixture/TRX | Chưa apply live. |
| ESP32-CAM firmware | PlatformIO build + independent build PASS | sanitized output + commit | Không flash. |
| Physical ESP32-CAM | DEFERRED / NOT VERIFIED | Xác minh model/board, serial boot, endpoint và snapshot/stream sau phê duyệt riêng | Operator từng báo thiết bị trên COM4; Windows từ chối mở cổng và không có boot confirmation. Chưa flash. Screen Capture không thay thế bằng chứng này. |
| Manual irrigation software | Workflow bounded fail-closed đã tích hợp; focused 26/26 và QA độc lập 97/97 PASS; SQL concurrency 1/1 | test output, SQL disposable fixture, source revision | Không xác minh phần cứng; flags vẫn tắt. |
| Automatic irrigation | Source candidate `da25b4f` có rule CRUD, bounded opt-in worker, owner-scoped paginated history API/UI; isolated Testing runtime có 6 dry-run evaluations. Phase 3 Browser MCP đã smoke-test history và giao diện dry-run trên fixture; default EvaluationEnabled=false, DryRun=true; chưa có sensor/actuator acceptance. | Backend 320 passed/25 skipped; focused QA 38/38; SQL targeted developer 3/3 và independent 2/2; runtime SQL xác nhận 6 rows `IsDryRun=1, CommandCreated=0` và 0 DeviceCommands; Phase 3 browser report | Software dry-run, không chứng minh telemetry sensor thật, multi-instance fairness hoặc tưới vật lý. Soil calibration chưa verified. |
| Pump/relay physical | NO-GO | bench evidence và approval riêng | Không thao tác trong demo telemetry-only. |

### Evidence nền trên candidate `da25b4f` (trước Phase 3)

- Backend: **320 passed, 25 skipped, 0 failed**; 25 SQL opt-in tests skipped. Independent focused QA **38/38**; disposable SQL tests developer **3/3**, independent **2/2**.
- Frontend: **146/146 PASS** with maxWorkers=4, typecheck/build PASS. Browser MCP khi đó mới xác nhận login/register render, empty login invalid và unauthenticated redirect. Phase 3 authenticated acceptance được báo cáo riêng, trên branch/runtime fixture khác.
- Historical isolated runtime: DB Ready, MQTT Disabled, command creation/dispatch false, ACK off; 11 migration history rows, no EF model drift at that checkpoint. Current source has 12 migrations; migration #12 (CaptureSource) was later rehearsal-tested on a disposable clone; independent LocalDB/DBCC rerun remains blocked and live application is not claimed. Counts at the old run: 4 users, 2 devices, 1 rule, 6 evaluations, 0 commands, 0 sensor readings, 1 synthetic camera and snapshot. All evaluations dry-run with no command.
- API paths: registration/login/me, device ownership denial, Dashboard, empty Sensors/Alerts, rule create/toggle/history/pagination, manual/pump reject 409, synthetic camera snapshot/JPEG/MJPEG PASS.
- Vite HTTP smoke: `/`, `/login`, `/dashboard`, `/cameras`, `/irrigation` HTTP 200; module config pinned to test Backend 5291. Google OAuth origin 403, iframe font CORS and THREE.Clock warnings were noted then. Phase 3 recorded OAuth-origin 403 and font CORS; no white-screen crash in inspected pages.

### Evidence Phase 4 — 08/12/2026

- Source baseline: HEAD `1b02a5b` trên `integration/deadline-delivery`. Working tree hiện có thay đổi firmware/tests sau baseline; không gán kết quả test cho dirty delta nếu chưa rerun.
- Backend focused MQTT publisher tests: 6/6 PASS. Native host test evidence: 16 actuator-safety routines và 31 command-protocol assertions, có independent rerun. ESP32 telemetry và ESP32-CAM PlatformIO build-only PASS. Không flash và không publish MQTT.
- Live preflight lịch sử chỉ đọc: `SmartFarmMiniDb` có 8 migration records tại thời điểm đó; clone rehearsal lịch sử đạt 11 migrations; Phase 5 đã áp dụng đủ 12 migrations trên clone disposable mới. Đây không phải bằng chứng migration đã được áp dụng lên live DB. Không migration/ghi live trong task này.
- Camera COM4 được nhận diện là USB-serial, nhưng sau RESET cổng không mở được; không có serial boot confirmation và không flash. Camera vật lý vẫn NOT VERIFIED.
- Chi tiết: `.ai/SMARTFARM_DEADLINE_DELIVERY_PHASE4_REPORT.md`, `.ai/PHASE4_HOST_CPP_TEST_REPORT.md`, `.ai/PHASE4_LIVE_DB_REHEARSAL_REPORT.md`. Không gộp synthetic Browser fixture hoặc build-only với hardware acceptance.

### Phase 5 — latest working-tree test evidence

- Scope: HEAD `1b02a5b` cộng đúng năm file firmware delta được gửi cho QA; không áp dụng các kết quả này cho source ngoài phạm vi.
- Backend SQL opt-in suite: **347/347 PASS**. Native host check: **17 safety routines + 31 protocol assertions PASS**. ESP32 PlatformIO final build: **PASS**.
- Independent QA đang rerun trên cùng delta; chờ kết quả trước khi đánh dấu independent verification complete.
- NVS write-failure/reboot thật, board GPIO, relay polarity/wiring và physical output chưa xác minh. Firmware command/output vẫn hard-disabled. **ACTUATOR_CONTROL: NO-GO**.

## 5. Hardware/component inventory

| Component | Vai trò | Evidence/qualification |
|---|---|---|
| ESP32 DevKit V1 | Telemetry node | Existing firmware; dùng đúng môi trường đã kiểm tra. |
| DHT11 | Air temperature/RH | HIL response được ghi tại checkpoint trước. |
| YL-38 + YL-69 | Raw ADC GPIO34 | Chưa calibrated thành soil percentage; điện cực điện trở có nguy cơ ăn mòn. |
| Float switch | Binary water state GPIO27 theo README | Cần xác nhận cực tính; không đo phần trăm liên tục. |
| Relay / pump output | Safety core và host fake có trong source; physical GPIO adapter/command intake vẫn không nối hoặc bị compile-time khóa | Host safety/protocol tests và PlatformIO build-only PASS theo Phase 4 evidence; fake store mô phỏng reboot. NVS/power-loss thật, wiring, polarity và board pinout chưa được xác minh | Không nối relay/pump hoặc bật locks. Blob NVS kích thước cũ fail-closed; ACTUATOR_CONTROL NO-GO. |
| Mini pump/tubing | Irrigation hardware mục tiêu | Chưa thao tác trong task này; cần xác nhận dòng khởi động và fail-safe. |
| Nguồn 5V ổn định | Board/relay/pump theo sơ đồ | Xác minh polarity/current/common ground trước bench test được duyệt. |
| ESP32-CAM AI Thinker + OV2640 | Camera reference | Board/model/stream chưa xác minh; physical acceptance DEFERRED. Screen Capture demo không dùng camera board. |
| USB-to-serial | Programming/debug | Flash cần approval riêng; kiểm tra logic voltage/GND/boot pins. |
| PC, SQL Server, MQTT broker | Local services | Kiểm tra DB/broker identity trước khi chạy, không log secrets. |

## 6. Final submission checklist

- [ ] Điền thông tin trường/sinh viên/giảng viên theo template.
- [ ] Gắn từng PASS với report, log, test revision cụ thể.
- [ ] Phân biệt source review, unit tests, SQL fixture, synthetic provider, Browser runtime và physical HIL.
- [ ] Đối chiếu ERD với migration/schema hiện hành.
- [ ] Chỉ chèn screenshot đã được phép và redact dữ liệu cá nhân.
- [ ] Cập nhật manual/automatic irrigation status sau tích hợp; ghi riêng source, automated tests, isolated runtime và physical evidence.
- [x] Cập nhật Browser/camera/hardware status bằng Phase 3 evidence; physical ESP32-CAM DEFERRED / NOT VERIFIED. Screen Capture software fallback acceptance còn chờ QA/Browser.
- [ ] Ghi limitations, test skipped và blockers.
- [ ] Chạy regression cuối phù hợp source revision.
- [ ] Quét secrets, token, database files, test artifacts, private camera images trước nộp.
- [ ] Kiểm tra PDF/Word layout theo template trường.
- [ ] Chuẩn bị fallback recording telemetry-only nếu broker/device mất kết nối.
- [ ] Xin approval trước flash, migration, MQTT command, relay hoặc pump.

## 7. Deadline

- Software feature freeze: 09/12 buổi tối.
- Code freeze target: 10/12 12:00 Asia/Saigon.
- Submission deadline: 11/12.
- Hardware blockers: soil ADC samples cho khô/ẩm; camera vật lý/stream; edge-safe pump/relay acceptance. Phase 3 Browser proof chỉ áp dụng cho authenticated software acceptance với dữ liệu synthetic.
- Chính sách demo: ưu tiên monitoring software ổn định và nêu hạn chế trung thực; không vượt safety gate hoặc tạo kết quả giả.
