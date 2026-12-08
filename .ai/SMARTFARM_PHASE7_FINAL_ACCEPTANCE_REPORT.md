# Smart Farm Mini — Phase 7 Final Acceptance

**Ngày:** 08/12/2026 (Asia/Saigon)
**Nhánh:** `integration/deadline-delivery`
**Tested source:** `f2afda4a6621c06f1492e6bcbcd6954a62121000`
**HEAD trước final Phase 7 commit:** `238ee84191f05db2a01c7a82bf4688bdbb63e99` (Phase 6 report only). Source code không đổi so với tested source.

## Kết quả tổng hợp

| Hạng mục | Trạng thái | Bằng chứng |
|---|---|---|
| Demo startup/shutdown scripts | **PASS — review** | PowerShell 5.1 parse pass; exact DB/12 migrations, port/disk checks, health checks, flags fail-closed; shutdown chỉ nhận diện tiến trình trong manifest theo PID/start time/command line. |
| Startup run | **BLOCKED SAFELY** | Script xác minh LocalDB clone và migration history, sau đó dừng vì port 5218 đang được một process khác dùng; không dừng process đó và không khởi động service trùng. Vì vậy clean startup/recovery chưa được thực thi. |
| Demo DB identity/runtime | **PASS** | `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38`, Ready; 12 migrations; MQTT TLS 8883 Connected; telemetry SUBACK GrantedQoS1. |
| Physical telemetry | **PASS** | SQL clone lúc `2026-12-08T14:39:53Z`: AirTemperature 30.20 °C, AirHumidity 78.90%, WaterLevel 100%; Browser Dashboard/Device Details Online; SignalR Connected. |
| CSV export | **PASS** | Browser tải 293 AirTemperature rows; header gồm UTC timestamp/value/min/max/sampleCount/unit; 293/293 timestamp/value/unit tuples khớp SQL. Soil export bị tắt khi chưa hiệu chuẩn. |
| Screen Capture lifecycle | **PASS có giới hạn** | Preview/changing plant, upload HTTP 201, hai snapshot `SCREEN_CAPTURE` được lưu và tồn tại sau reload. Sau Stop: video track `readyState=ended`, stream track ended, `srcObject=null`, UI inactive. App dùng `track.stop()`, do đó browser-generated `ended` event count 0 — không được coi là lỗi. Chrome toolbar indicator không thể xác minh qua page DOM. |
| Synthetic vs physical camera | **PASS phân biệt** | Camera provider synthetic, Offline, không gắn device; không có claim về ESP32-CAM vật lý. |
| Irrigation | **PASS — dry-run only** | Một evaluation bị Blocked bởi soil calibration/stale input; `IsDryRun=1`, `CommandCreated=0`; rule test đã tắt. |
| Command safety | **PASS** | Health: creation=false, dispatch=false, ACK subscription=false. Năm command lịch sử vẫn Pending; không tạo/publish command mới. |
| Migration clone rehearsal | **PASS** | Restored disposable clone có 12 migration records; second update no-op; no model drift; DBCC and business data preservation passed theo rehearsal QA. Live `SmartFarmMiniDb` không được truy cập/ghi trong Phase 7. |
| Regression | **PASS** | Backend 332 passed / 27 skipped / 0 failed. Frontend 157/157; typecheck/build pass. SQL integration tests isolated fixture/rehearsal passed in prior evidence; không chạy lại vì source không đổi. |
| Native tests / independent QA | **PASS — 2 lần chạy độc lập trong Phase 7** | Developer và QA đều build/run `actuator_safety_core_tests` và `command_protocol_tests` bằng MSVC 19.44.35230.0 x64; cả 4 compile và 4 executable exit code 0. Mỗi lần build phát sinh 6 và 3 cảnh báo C4996 `strcpy`; không có TRX/stdout logs được giữ. |
| Token incident | **NOT VERIFIED** | Review logging không thấy middleware log credentials/headers/tokens. Token test từng xuất hiện trong tool output; lifetime policy là 15 phút nhưng `exp` của token cụ thể không được decode/kiểm tra hay individually invalidate. Không tái sử dụng. |
| Academic PDF/presentation | **PASS sau khi render và kiểm tra** | Final DOCX/PDF và deck PDF được tạo tại `output/`; page count/visual inspection ghi trong deliverables. Placeholder danh tính học thuật vẫn giữ theo yêu cầu. |
| Demo video | **NOT CREATED** | Có kịch bản 7 phút và operator recording procedure; không tạo video file. |
| Live migration / PR | **NOT RUN / NOT PUBLISHED** | Tạo approval request #8–#12, không migration thật. Không push, PR hoặc CI mới. |

## Snapshot dữ liệu và an toàn

- Backend health thực đọc: database Ready, đúng clone; MQTT Connected qua TLS 8883; telemetry topic `smartfarm/device/FARM-ESP32-001/telemetry` GrantedQoS1; telemetryReady true; mọi command flags false.
- SQL chỉ query database clone. Bảng `DeviceCommands` vẫn có 5 bản ghi Status `1` (Pending); `CameraSnapshots` có 2 `SCREEN_CAPTURE` rows.
- Latest reading evidence: `2026-12-08T14:39:53Z`, AirTemperature `30.20 °C`, AirHumidity `78.90%`, WaterLevel `100%` (hiển thị nhị phân “Đủ nước”).
- Browser MCP page inspection xác nhận Dashboard có sensor cards và telemetry; ảnh overview được chụp tại “All Plant Pots” cho gateway/SignalR status và vẫn có hero empty-state copy. Ảnh Device Detail là bằng chứng trực quan cho `FARM-ESP32-001` readings sau khi chọn thiết bị. Không dùng hero copy làm bằng chứng rằng readings thiếu.
- Không vào `SmartFarmMiniDb`, database E2E cũ hoặc database khác; không chạy migration, publish MQTT command, flash firmware, vận hành actuator hoặc xóa dữ liệu.

## Remaining blockers / limitations

1. Phase 7 startup script chưa chạy thành công toàn vòng do port 5218 đã được process tồn tại chiếm; không dừng process không rõ quyền sở hữu. Dùng offline fallback nếu ports chưa được giải phóng an toàn.
2. Token-specific expiry/invalidation chưa xác minh; credential/security incident không được tuyên bố đã khắc phục.
3. Google OAuth vẫn 403 do origin allow-list; email/password login là luồng demo đã qua acceptance trước đó.
4. Embedded scene font CORS warning và `THREE.Clock` deprecated warning còn lại; không chặn Dashboard.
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
- Screenshots: `docs/demo-evidence/phase7-dashboard-telemetry.jpg`, `phase7-device-telemetry.jpg`, `phase7-camera-gallery.jpg`
- Visual render review: report 24 US Letter pages; presentation 10 slides (960×540); contact sheet for every page/slide reviewed by root and independent QA.

## Final verdict

- `DEMO_READY`: **CONDITIONAL** — telemetry, CSV, browser capture software, and clone-backed dashboard are verified. Startup script intentionally refuses an occupied port, so clean relaunch is still pending.
- `LIVE_MIGRATION`: **NOT RUN; separate approval required**.
- `REMOTE_PR_AND_CI`: **NOT PUBLISHED / NOT RUN**.
- `TOKEN_SPECIFIC_EXPIRY`: **NOT VERIFIED**.
- `AUTOMATIC_IRRIGATION`: **DRY-RUN ONLY**.
- `ACK_SUBSCRIPTION`: **DISABLED**.
- `COMMAND_CREATION` / `COMMAND_DISPATCH`: **DISABLED**.
- `PHYSICAL_ESP32_CAM`: **DEFERRED / NOT VERIFIED**.
- `ACTUATOR_CONTROL`: **NO-GO**.
