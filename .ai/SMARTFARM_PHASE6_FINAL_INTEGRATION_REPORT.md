# Smart Farm Mini — Phase 6 Final Integration Report

**Ngày:** 08/12/2026 (Asia/Saigon)
**Nhánh:** `integration/deadline-delivery`
**Release candidate đã kiểm thử:** `f2afda4a6621c06f1492e6bcbcd6954a62121000`
**Worktree:** `C:\Users\Lenovo\AppData\Local\Temp\SmartFarmDeadlineIntegration_20261207`

## Kết luận

Demo telemetry-only trên runtime cô lập đã hoạt động: ESP32 gửi dữ liệu qua EMQX, Backend lưu SQL, Dashboard cập nhật qua SignalR; luồng Screen Capture demo lưu snapshot và đọc lại sau reload. Không có lệnh mới được tạo hoặc publish. Việc triển khai database thật, camera vật lý và điều khiển actuator vẫn chưa được thực hiện.

| Hạng mục | Kết quả | Bằng chứng / giới hạn |
|---|---|---|
| Database QA độc lập | **PASS** | Clone rehearsal riêng từ backup đã xác minh; áp dụng migration #9–#12 trên clone, tổng 12 history records, EF update lần hai no-op, không model drift, DBCC/CHECKCONSTRAINTS sạch, so sánh dữ liệu nghiệp vụ hai chiều không phát hiện mất dữ liệu. Clone được giữ lại. |
| Migration trên `SmartFarmMiniDb` | **NOT RUN** | Không kết nối hoặc thay đổi database này trong Phase 6. Không chạy migration thật. |
| Runtime Backend | **PASS** | `http://127.0.0.1:5218`; `/health/ready`: DB `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38` Ready, MQTT Connected, TLS 8883, telemetry SUBACK GrantedQoS1, `FARM-ESP32-001` active. |
| An toàn lệnh | **PASS** | Runtime health xác nhận command creation=false, dispatch=false, ACK subscription=false. SQL giữ nguyên 5 command lịch sử ở trạng thái Pending; không tạo command mới, không publish command. |
| Telemetry vật lý | **PASS** | SQL clone ghi mẫu tự nhiên lúc `2026-12-08 14:09:22 UTC`: AirTemperature 30.0 °C, AirHumidity 77.8%, WaterLevel 100%. Thiết bị online, `LastSeenAtUtc` tiếp tục tăng. Dashboard hiển thị 30.2 °C, độ ẩm biến đổi theo telemetry, “Đủ nước”; timestamp cập nhật khi không reload. |
| Dashboard / SignalR | **PASS** | Browser MCP trên Chrome: login mới, Dashboard, trạng thái Connected, thiết bị và cảm biến hiển thị; F5 vẫn tải dữ liệu đã lưu. Không dùng browser tích hợp ChatGPT. |
| Browser flows | **PASS có giới hạn** | Register, Login, Logout, protected-route redirect, refresh-token recovery, Devices/Device Detail, Sensors, Alerts, Camera management, Irrigation, Command history, Profile và Settings đã được mở/kiểm tra. Cross-owner device trả 403; camera snapshot list của owner khác trả 404. CSV download chưa có bằng chứng hoàn tất. |
| Screen Capture và snapshot gallery | **PASS có giới hạn** | Operator chọn đúng tab plant-demo trong native picker và xác nhận preview hiện. Tải ảnh demo thành công; SQL có 1 `SCREEN_CAPTURE` snapshot, 114,865 bytes; ảnh 1920×832 mở được và còn trong gallery sau reload. Nguồn được gắn nhãn demo, không phải ESP32-CAM. Việc bấm nút Stop và quan sát trạng thái từng MediaStreamTrack chưa được xác minh riêng; reload/unmount đã kết thúc phiên chia sẻ và UI trở về trạng thái chưa chia sẻ. |
| Camera vật lý | **NOT VERIFIED** | Camera record test dùng provider `synthetic-test`, không liên kết device, vẫn Offline. Không flash hoặc kiểm thử ESP32-CAM vật lý. |
| Irrigation dry-run | **PASS** | Tạo rule thử nghiệm trên clone, chạy đúng 1 evaluation: `IsDryRun=1`, `CommandCreated=0`, decision Blocked với lý do soil chưa hiệu chuẩn/stale. Đã tắt rule sau kiểm tra. Command count vẫn là 5. Không có tưới thật. |
| Regression Backend | **PASS** | 332 passed, 27 skipped, 0 failed tại release candidate; các test SQL opt-in nằm trong nhóm skip và được kiểm thử riêng trên disposable fixture/rehearsal. |
| Regression Frontend | **PASS** | 157/157 test; typecheck và production build PASS. Build còn cảnh báo kích thước bundle >500 kB. |
| Firmware build | **PASS — build-only** | PlatformIO build telemetry ESP32 và camera `ai_thinker_esp32cam` đạt theo kiểm tra Phase 5. Không flash firmware. |
| Native protocol/actuator executables | **BLOCKED** | Không có cấu hình compiler MSVC/Windows SDK khả dụng trong môi trường kiểm tra; không cài thêm toolchain trong sprint. |
| Academic report PDF | **BLOCKED** | PDF review hiện có chưa được xác nhận là bản đồng bộ cuối; DOCX chưa được render/soát từng trang bằng Word/LibreOffice. Các trường danh tính học thuật vẫn là placeholder theo yêu cầu. |
| Presentation PDF | **PASS theo bằng chứng Phase 5** | Bản presentation final review đã được render và kiểm tra trực quan ở Phase 5; chưa tạo bản cập nhật riêng cho Phase 6. |
| Demo video | **NOT CREATED** | Chưa có video demo trong release candidate. |
| PR / CI từ xa | **NOT PUBLISHED** | Không push, không tạo PR, không có CI mới trên candidate này. |
| Điều khiển bơm/relay | **NO-GO** | Command creation/dispatch/ACK giữ disabled; không publish MQTT, không flash, không vận hành phần cứng. |

## Bằng chứng Runtime và dữ liệu

- Runtime chỉ sử dụng database clone `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38`; không dùng `SmartFarmMiniDb` hay E2E database cũ.
- Health sau khi khởi động: DB Ready; EMQX TLS/8883 Connected; topic `smartfarm/device/FARM-ESP32-001/telemetry` GrantedQoS1; thiết bị đã đăng ký/active.
- `SensorReadings` cho `FARM-ESP32-001` đạt 21,830 mẫu ở lần kiểm tra cuối; timestamp mới nhất tại đó là `2026-12-08 14:09:22 UTC`. SQL và Dashboard đều phản ánh WaterLevel dạng trạng thái nhị phân.
- Snapshot test được lưu dưới thư mục riêng trên ổ D:. SQL ghi `CaptureSource=SCREEN_CAPTURE`, byte length 114,865; file lưu trữ tồn tại và mở lại sau reload.
- Có đúng 5 command lịch sử Pending trước và sau thử nghiệm. UI trình bày chúng là Expired theo thời hạn; chúng không được phát lại.
- Browser E2E tạo một tài khoản test được chủ dự án cho phép, một camera `TEST ONLY`, một snapshot và một irrigation dry-run rule trên clone. Rule đã được tắt sau khi có một evaluation. Không có thay đổi trên database khác.

## Screen Capture: lỗi và cách khôi phục trong phiên thử

Lần upload đầu trả HTTP 400 vì ASP.NET multipart buffering báo không đủ dung lượng ổ đĩa. Kiểm tra hệ thống cho thấy ổ C: còn 0 GB; JPEG tạo từ preview là hợp lệ (81,504 bytes) nhưng request form không đọc được. Backend được khởi động lại chỉ cho clone với `ASPNETCORE_TEMP` và snapshot storage ở thư mục riêng trên ổ D:. Sau đó ảnh được lưu và mở lại thành công. Không có source code thay đổi.

Để khởi động lại demo trên máy này, cần giữ hai đường dẫn tạm/storage ở ổ còn dung lượng; cấu hình process trước đây trên ổ C: sẽ gặp lại lỗi multipart nếu ổ vẫn đầy. Không xóa tệp người dùng để giải phóng dung lượng.

## Kiểm thử học thuật và bảo mật

- Tool log của lần khởi động trước đã chứa một bearer token trong đầu ra chẩn đoán. Giá trị không được sao chép vào báo cáo hoặc source. Các phiên test đã logout qua ứng dụng và refresh token không còn trong browser storage. Vì access token stateless có thể còn hiệu lực tới khi hết hạn, coi token đó là đã lộ trong phạm vi môi trường test cô lập; không tái sử dụng. Không có bằng chứng JWT signing key production bị lộ.
- Google Identity Services tiếp tục trả 403/FedCM do origin/client configuration; đây là vấn đề riêng, không chặn email/password authentication.
- Cảnh báo `THREE.Clock` deprecated và bundle-size advisory không làm fail build/test, không xử lý trong release sprint.
- Không đưa credential, JWT, refresh token, backup, database export, MDF/LDF hay compiler intermediate vào báo cáo.

## Git và artifacts

- HEAD được kiểm thử: `f2afda4a6621c06f1492e6bcbcd6954a62121000` (`docs: finalize Phase 5 acceptance and demo artifacts`). Không có source change nào trong Phase 6.
- `git diff --check` PASS trước khi tạo báo cáo này.
- Giữ nguyên các mục untracked có sẵn; không xóa hoặc stage artifacts khác. Báo cáo Phase 6 là tài liệu mới duy nhất dự kiến đưa vào commit local.
- Không push, không tạo PR và không merge; remote CI chưa chạy cho release candidate này.

## Việc còn lại trước khi gọi là release hoàn chỉnh

1. Giải phóng dung lượng C: theo quyết định của operator hoặc tiếp tục dùng cấu hình ASP.NET temp/snapshot trên ổ D:.
2. Nếu cần tiêu chí đầy đủ Screen Capture, chạy lại phiên native picker rồi bấm Stop sharing và xác minh track `ended` trực tiếp; hiện đã xác nhận preview, upload, gallery, reload và UI trở về trạng thái chưa chia sẻ.
3. Xác minh CSV download thực tế bằng một file export; chưa coi Browser CSV là PASS dù unit tests có coverage.
4. Khôi phục MSVC/Windows SDK trong môi trường được hỗ trợ để chạy native protocol/actuator executables.
5. Render lại DOCX/PDF học thuật, điền danh tính chính thức khi có thông tin, kiểm tra từng trang; tạo/duyệt video demo nếu yêu cầu nộp.
6. Chỉ sau phê duyệt riêng mới push/PR hoặc thực hiện live database migration, firmware flash hay kiểm soát phần cứng.

## Verdicts

- `RELEASE_CANDIDATE_HEAD`: `f2afda4a6621c06f1492e6bcbcd6954a62121000`
- `DATABASE_INDEPENDENT_QA`: **PASS — clone only**
- `LIVE_MIGRATION_STATUS`: **NOT RUN**
- `INTEGRATED_RUNTIME_READY`: **PASS — telemetry-only clone runtime**
- `PHYSICAL_TELEMETRY_VERIFIED`: **PASS**
- `BROWSER_ACCEPTANCE`: **PARTIAL** — CSV file completion and direct MediaStreamTrack stop verification remain open
- `SCREEN_CAPTURE_BROWSER_VERIFIED`: **PASS có giới hạn**
- `SNAPSHOT_GALLERY_VERIFIED`: **PASS**
- `AUTOMATIC_IRRIGATION_DRY_RUN_VERIFIED`: **PASS — one blocked dry-run record, zero command**
- `FINAL_BACKEND_REGRESSION`: **PASS — 332 passed, 27 skipped**
- `FINAL_FRONTEND_REGRESSION`: **PASS — 157 passed; typecheck/build PASS**
- `NATIVE_FIRMWARE_TESTS`: **BLOCKED** — compiler toolchain unavailable; PlatformIO builds PASS
- `INDEPENDENT_QA`: **PASS for database clone rehearsal; PARTIAL for native/browser edge checks**
- `ACADEMIC_REPORT_PDF`: **BLOCKED**
- `PRESENTATION_PDF`: **PASS based on Phase 5 visual review; no Phase 6 refresh**
- `DEMO_VIDEO_STATUS`: **NOT CREATED**
- `LOCAL_RELEASE_COMMIT`: **COMMITTED LOCALLY** — this report is the only Phase 6 change; no source changes
- `REMOTE_PR_AND_CI`: **NOT PUBLISHED / NOT RUN**
- `FEATURE_FREEZE_STATUS`: **OPEN** — feature freeze scheduled 09/12/2026 20:00
- `REMAINING_P0_P1_BLOCKERS`: **None confirmed for telemetry-only runtime**; academic PDF, CSV, native executables and explicit track-stop evidence remain acceptance gaps.
- `DEMO_READY`: **CONDITIONAL** — local telemetry + software Screen Capture demo works; C: disk-full environment and remaining release artifacts require attention.
- `ACTUATOR_CONTROL`: **NO-GO**
