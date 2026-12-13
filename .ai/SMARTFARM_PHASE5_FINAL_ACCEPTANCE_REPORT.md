# SMART FARM MINI — Phase 5 final acceptance and release preparation

**Ngày:** 08/12/2026 (Asia/Saigon)
**Nhánh/worktree:** `integration/deadline-delivery` — isolated worktree
**HEAD:** `c0c5552b4d278023bb16c1e05d622b66bafc8ec6`
**Screen Capture source commit:** `f045428946eedbf77258921dbc6e1a262739e163`

## Tóm tắt kết quả

| Hạng mục | Kết quả | Bằng chứng và giới hạn |
|---|---|---|
| Isolated runtime | PASS có giới hạn | Chỉ dùng fixture `SmartFarmDeadlineHttpE2E_4d14d5ad6b0244328ba217c6dd4a8ded`; xác nhận đúng `DB_NAME()`, đủ 12 migrations. Runtime test chỉ bật camera software; MQTT disabled, command creation/dispatch/ACK disabled, irrigation dry-run. API và Vite đã dừng graceful sau kiểm tra. |
| Plant demo source | PASS | `docs/demo-assets/screen-capture-plant-demo.html` dùng ảnh AI-generated cục bộ, có chọn ảnh/clock/fullscreen và label `LOCAL DEMO CONTENT — NOT ESP32-CAM FOOTAGE`. Không gửi request mạng, không đưa ra sensor/camera evidence. |
| Screen Capture Browser acceptance | BLOCKED | Browser MCP lần đầu truy cập từ port 5292; đăng ký bị browser CORS block vì API chỉ cho phép origin 5173. Đã chuyển sang đúng origin 5173 nhưng bridge/tab timeout, không có xác nhận native picker, preview thật, capture/gallery/reload hoặc track release. Không bypass trust boundary. |
| Snapshot authenticated HTTP E2E | PASS | Valid JPEG 201; metadata `SCREEN_CAPTURE` và UTC; gallery/image GET 200, byte-exact; malformed 400; oversized 413; unauthenticated 401; cross-owner upload/retrieval 404; camera disabled/non-Monitoring 409. Database insert failure trả 500 và compensation không để lại row/file orphan. |
| Gallery/persistence | PASS qua HTTP | Snapshot tồn tại trong fixture và được đọc lại qua gallery + image endpoint. **Browser UI gallery/reload vẫn BLOCKED**, không gộp hai loại bằng chứng. |
| Ownership | PASS qua HTTP | Owner truy cập được; tài khoản khác không tải lên/đọc ảnh snapshot của owner. Camera ownership check trả 404 ngoài scope. |
| Media-track cleanup | PASS qua unit tests; Browser NOT VERIFIED | Mock tests xác nhận dừng khi stop/ended/unmount/đổi nguồn. Không xác minh stream thật trong Chrome. |
| Migration #8→#12 clone rehearsal | PASS trên disposable clone | Backup copy/hash được xác minh; restored clone `SmartFarmPhase5Migration12_5c7571a458bc415eaf6c86a0bb1281b2`; 12 history entries; EF no-drift; repeat update no-op; DBCC CHECKDB PASS; business row counts/checksums và 5 lệnh Pending không đổi. Chỉ rehearsal; `SmartFarmMiniDb` không được truy cập hoặc sửa. |
| Independent QA | BLOCKED một phần | Source/design review PASS. QA agent không tự chạy lại LocalDB restore/migrations/DBCC; không gọi kết quả orchestrator là independent execution PASS. |
| Backend regression | PASS | 332 passed, 27 skipped, 0 failed; snapshot store 5/5. 27 lượt skip gồm SQL opt-in; migration/upload fixture chạy riêng 1/1 trên disposable database. |
| Frontend regression | PASS | 28 files / 157 tests PASS; typecheck/build PASS. Còn cảnh báo bundle >500 kB và test mock canvas warning; không làm fail build/test. |
| Firmware / camera vật lý | DEFERRED / NOT VERIFIED | PlatformIO telemetry và ESP32-CAM build-only PASS sau khi tạo ignored placeholder config từ example; không flash, không dùng credentials. Không có boot/stream evidence từ board. Native firmware test runner không có sẵn. |
| Live migration / actuator | NOT AUTHORIZED / NO-GO | Không chạy migration trên `SmartFarmMiniDb`, không publish MQTT, không bật command/ACK, không flash, không relay/bơm. `ACTUATOR_CONTROL: NO-GO`. |

## Runtime và HTTP E2E chi tiết

- Test database: `SmartFarmDeadlineHttpE2E_4d14d5ad6b0244328ba217c6dd4a8ded`; storage riêng trong thư mục Temp cùng tên. Sau E2E: 5 users, 4 cameras, 1 CameraSnapshot, 0 DeviceCommands.
- Health xác nhận DB fixture đúng, DB Ready, MQTT Disabled, command creation/dispatch false, ACK false, telemetry subscription không bật; irrigation evaluation off/dry-run. Không dùng cấu hình Development mặc định.
- CORS issue của lần thử đầu chỉ xuất hiện khi Frontend chạy tại `127.0.0.1:5292`; cấu hình API hiện chỉ cho origin dev `127.0.0.1:5173`/`localhost:5173`. Không thay backend CORS policy. Sau đó Frontend được chạy tại 5173 với API 5218, nhưng Browser MCP không giữ được tab.
- Log trình duyệt có lỗi Google GSI origin/FedCM và lỗi tải font riêng; đây không phải bằng chứng Screen Capture crash. Vite ghi nhận cảnh báo deprecated `THREE.Clock`.

## Migration rehearsal #8→#12

- Rehearsal sử dụng bản backup đã xác minh, restore thành DB tên duy nhất và file MDF/LDF riêng; không dùng `WITH REPLACE`.
- Baseline sau restore: đúng 8 migration records; user 3, device 3, SensorReadings 25,531, DeviceCommands 5, RefreshTokens 50, Alerts 4. Các command đều Pending; checksum commands `-1139977854`, SensorReadings `-440944624`.
- EF Core database update target clone đã áp dụng #9–#12. Sau đó đúng 12 records; các count/checksum nghiệp vụ không đổi; DeviceCommands vẫn 5 Pending, expiry/status/payload checksum giữ nguyên. `CaptureSource` là `nvarchar(32)` non-null, default `PROVIDER_CAPTURE`; các FK/index/check constraint kỳ vọng được kiểm tra.
- `has-pending-model-changes` trả no drift; update lần hai không apply thêm migration; DBCC CHECKDB exit 0. Clone và backup được giữ lại.
- Independent QA source review ghi nhận các guard/lineage hợp lý; chạy lại LocalDB/DBCC độc lập bị giới hạn môi trường. Trước bất kỳ live migration nào cần QA độc lập có thể thực thi và phê duyệt deployment riêng.

## Academic artifacts

- Markdown report, checklist, traceability, diagrams, HTML nine-slide presentation, local plant demo and 7-minute speaker notes được cập nhật theo trạng thái Phase 5.
- DOCX học thuật đã được cập nhật nội dung nhưng chưa render qua Word/LibreOffice; academic-report PDF review cũ chưa đồng bộ nên không dùng nộp cuối. Phase 5 acceptance report PDF và presentation PDF đã được render, kiểm tra trực quan.
- Giữ placeholder trường/khoa/môn học/giảng viên/họ tên/mã sinh viên; không tự điền. Plant image là AI-generated/local demo asset, không có nguồn bên ngoài và không phải ảnh thật. Trang ghi rõ giới hạn nội dung.

## Việc còn lại trước nộp

1. Khôi phục Browser MCP ổn định và hoàn thành native picker → preview → capture → gallery/reload → stop/track cleanup trên đúng frontend origin 5173; lưu screenshot không chứa credentials.
2. Độc lập chạy lại rehearsal SQL/DBCC nếu yêu cầu QA execution; không chạy trên live DB.
3. Dùng renderer Word/LibreOffice được hỗ trợ để cập nhật academic-report PDF và kiểm tra DOCX từng trang. Điền placeholder học thuật từ thông tin chính thức.
4. ESP32-CAM vật lý vẫn deferred; không flash trong Phase 5. Soil calibration cần mẫu ADC đất khô/ẩm thật.
5. Live DB, MQTT command/ACK, actuator và firmware chỉ thay đổi sau phê duyệt riêng; hiện không thực hiện các thao tác này.

**Verdict:** Software/API E2E và migration rehearsal trên clone đã có bằng chứng. Full Browser acceptance và independent execution QA chưa hoàn tất. Local demo readiness: **CONDITIONAL**. Live migration approval: **REQUIRED**. Physical ESP32-CAM: **DEFERRED / NOT VERIFIED**. `ACTUATOR_CONTROL: NO-GO`.
