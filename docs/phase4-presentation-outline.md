# Smart Farm Mini — Kịch bản thuyết trình học thuật Phase 4

> Bản speaker notes đồng bộ với slide HTML/PDF Phase 4. Tổng thời lượng 7:00. Báo cáo này không có thông tin trường, môn học, giảng viên hoặc sinh viên do chưa được cung cấp. Chỉ dùng kết quả và ảnh theo đúng nhãn evidence bên dưới.

## Slide 1 — Đề tài, mục tiêu (0:30)

**Hiển thị:** Tên đề tài; các trường `[Trường/Khoa]`, `[Học phần]`, `[Giảng viên]`, `[Sinh viên/MSSV]` để trống đến khi có thông tin chính thức.

**Lời thoại:** “Smart Farm Mini là hệ thống IoT theo dõi điều kiện môi trường vườn. Đồ án tập trung vào thu thập telemetry, lưu lịch sử, cập nhật giao diện và cảnh báo. Phần bơm và relay vẫn bị khóa, chưa được nghiệm thu vật lý.”

## Slide 2 — Vấn đề và phạm vi (0:35)

- Quan sát nhiệt độ, độ ẩm không khí và trạng thái phao.
- Theo dõi lịch sử, dữ liệu cũ, trạng thái offline và cảnh báo.
- SoilMoisture chưa hiệu chuẩn bằng mẫu đất; WaterTemperature chưa tích hợp.

**Lời thoại:** “Mục tiêu là giúp người dùng quan sát thay đổi môi trường và phát hiện khi thiết bị mất kết nối. Các số liệu HIL của DHT11 và phao có từ checkpoint trước. YL-69 hiện chỉ là số ADC thô; không trình bày thành phần trăm độ ẩm đất.”

## Slide 3 — Kiến trúc (0:45)

- ESP32 → MQTT broker → ASP.NET Core Web API → SQL Server.
- REST truy vấn và SignalR cập nhật client; React/TypeScript hiển thị.
- Các SVG kiến trúc và ERD ở `docs/phase4-diagrams/`.

**Lời thoại:** “Thiết bị gửi telemetry qua MQTT. Backend xác thực payload, lưu bản ghi bằng EF Core và cung cấp REST/SignalR cho ứng dụng React. Các sơ đồ mô tả software architecture, không phải sơ đồ wiring. Camera test provider và tưới dry-run cũng không phải bằng chứng phần cứng.”

## Slide 4 — MQTT, sensors và dữ liệu (0:50)

- Topic telemetry: `smartfarm/device/{deviceCode}/telemetry`.
- Payload có message ID, sensor type, value, unit và timestamp UTC.
- QoS 1/PUBACK là xác nhận protocol; không chứng minh UI đã nhận event hoặc bơm đã hoạt động.
- HIL trước đây ghi nhận DHT11 và chuyển trạng thái phao; Phase 3 browser dùng dữ liệu seed.

**Lời thoại:** “Mỗi reading có định danh và thời điểm để backend xác thực, chống trùng và lưu lịch sử. HIL trước đó đã kiểm tra telemetry thật của nhiệt độ, độ ẩm và phao. Ảnh dashboard trong Phase 3 được tạo từ fixture; nó chỉ chứng minh cách UI hiển thị dữ liệu tổng hợp, không chứng minh một lượt truyền MQTT mới.”

## Slide 5 — Dashboard, sensors và owner scope (0:55)

- Phase 3 Browser MCP đã xác nhận register/login, refresh session, logout, protected route.
- Dashboard, sensor history/chart và owner isolation chạy trên database disposable.
- Screenshot mang nhãn **SYNTHETIC FIXTURE**; thiết bị hiển thị offline/stale.

**Lời thoại:** “Trong runtime test cô lập, hai tài khoản xác minh phân quyền sở hữu. Dashboard và trang Sensors hiển thị readings được seed để kiểm tra card, biểu đồ, summary và timestamp. Các ảnh có nhãn synthetic và trạng thái offline. Chúng không được dùng như kết quả sensor realtime.”

**Ảnh:** [Dashboard synthetic](phase3-evidence/dashboard-synthetic-fixture.jpg), [Sensors synthetic](phase3-evidence/sensors-synthetic-fixture.jpg).

## Slide 6 — Alerts và camera (0:40)

- Alert synthetic được resolve trong giao diện; không phát sinh từ cảm biến thật.
- Camera UI/backend và snapshot synthetic đã được kiểm tra với **TEST PROVIDER** ở Phase 3.
- Screen Capture demo là implementation software-only mới trong working tree; independent QA/Browser acceptance còn pending. Có thể mở `docs/demo-assets/screen-capture-plant-demo.html`: trang dùng SVG nội tuyến, không gọi mạng, cho chọn hình minh họa, xem đồng hồ/elapsed local và fullscreen; đây không phải telemetry. Người dùng tự chọn tab trong Chrome; JPEG upload không phải footage ESP32-CAM và không đổi camera status.
- Physical ESP32-CAM: **DEFERRED / NOT VERIFIED**; không có serial boot confirmation, không flash, không xác nhận stream vật lý.

**Lời thoại:** “Lifecycle cảnh báo được kiểm tra bằng bản ghi test. Camera snapshot lịch sử dùng provider synthetic. Screen Capture là một đường demo riêng do người dùng chọn nguồn trong trình duyệt; nó chỉ tải JPEG demo, không phải ảnh từ ESP32-CAM, và acceptance trên Chrome vẫn chờ QA. Camera vật lý được hoãn: COM4 không có boot confirmation, không flash và không khẳng định có stream.”

## Slide 7 — Irrigation và firmware safety (0:45)

- Automatic irrigation được trình bày ở chế độ dry-run; không tạo command.
- Firmware command intake/GPIO output còn compile-time disabled.
- Host test dùng fake output/storage; chưa chứng minh NVS power-loss, relay polarity hoặc nước chảy.
- `ACTUATOR_CONTROL: NO-GO`.

**Lời thoại:** “Irrigation evaluation chỉ tạo history dry-run, không đưa command tới thiết bị. Firmware safety tests dùng fake output và storage để kiểm tra logic, kể cả trạng thái STOP sau mô phỏng reboot. Điều đó chưa xác minh NVS trên board hoặc relay thật. Vì vậy không nối bơm và không bật điều khiển.”

## Slide 8 — Kiểm thử và migration rehearsal (0:50)

- Phase 3 baseline: Backend/SQL fixture 346/346; Frontend 146/146, typecheck/build PASS.
- Phase 4 focused tests: MQTT publisher 6/6; host 16 safety routines và 31 protocol assertions; PlatformIO telemetry/camera build-only PASS. Screen Capture mới chưa được tính là Browser PASS.
- Phase 5 dirty delta (HEAD `1b02a5b` + 5 firmware paths): Backend SQL opt-in 347/347; host 17 safety routines + 31 protocol assertions; final PlatformIO build PASS. Independent QA rerun đang chờ.
- Current source contains 12 EF migrations; #12 adds `CameraSnapshots.CaptureSource`. Clone rehearsal evidence is historical at 11/11 before migration #12; `SmartFarmMiniDb` had 8 records at the old preflight. No current test proves #12 applied or rehearsed, and no migration ran in this task.
- Các số liệu được scope theo revision; Phase 5 independent QA chưa hoàn tất.

**Lời thoại:** “Các kết quả được tách theo phạm vi và revision. Phase 3 có regression backend/frontend và Browser fixture. Phase 4 có publisher tests, host fake tests và hai firmware build không upload. Trên delta firmware Phase 5, Backend SQL opt-in suite đạt 347 trên 347, host assertions và PlatformIO build cũng đạt; QA độc lập đang rerun. Source hiện có 12 migration, trong đó migration mới nhất bổ sung nguồn chụp snapshot. Bằng chứng clone cũ dừng ở 11; không lấy nó làm bằng chứng cho migration thứ 12, và không tuyên bố đã áp migration live.”

## Slide 9 — Kết luận, giới hạn, demo dự phòng (1:10)

- Soil calibration: cần tối thiểu 30 mẫu đất khô và 30 mẫu đất ẩm ổn định.
- Physical ESP32-CAM/continuous stream: DEFERRED / NOT VERIFIED. Screen Capture có thể là demo thay thế software-only sau Browser QA, nhưng không phải ESP32 footage/status. Live migration chưa áp dụng.
- NVS write-failure/reboot thật, relay/wiring/polarity chưa được xác minh trên board; firmware outputs vẫn disabled, actuator NO-GO.
- Nếu broker hoặc board offline: dùng ảnh Phase 3 đã ghi rõ synthetic/dry-run hoặc Screen Capture software demo chỉ sau Browser QA; không gọi nguồn browser là ESP32 footage và trình bày HIL lịch sử riêng, không gọi fixture là live.

**Lời thoại:** “Kết quả đạt được là nền tảng monitoring, kiểm thử software và rehearsal trên database clone. Những phần còn thiếu gồm mẫu hiệu chuẩn soil, xác minh camera vật lý và acceptance an toàn cho actuator. Nếu thiết bị hoặc broker không sẵn sàng, tôi chuyển sang ảnh synthetic đã gắn nhãn, giải thích đây là UI evidence và trình bày HIL ở checkpoint trước như một bằng chứng riêng. Không gửi MQTT command, không flash hoặc bật bơm trong buổi trình bày.”

## Backup demo checklist

1. Trước demo, kiểm tra branch/build/runtime đúng revision và health chỉ trên môi trường đã được phép; command creation/dispatch phải false.
2. Nếu thiết bị online, chỉ quan sát telemetry tự nhiên; đối chiếu Serial, backend, SQL và Dashboard trong môi trường được phép.
3. Nếu broker/ESP32 offline, dùng dashboard, sensors, camera synthetic hoặc Screen Capture software-only (chỉ sau khi QA xác nhận), cùng irrigation dry-run screenshots; đọc nguyên nhãn synthetic/test/dry-run và nói rõ Screen Capture không phải camera phần cứng.
4. Nếu browser/Screen Capture acceptance chưa PASS, chỉ giới thiệu trang plant như local illustration source, không upload/không gọi là camera evidence. Khi được phép demo Screen Capture sau QA, chọn tab local plant page; không có network call từ trang đó, không có telemetry.
5. Trình bày test results theo scope và nêu giới hạn. Không seed shared/live DB, publish command, flash board hoặc điều khiển relay/bơm.

## Tài liệu trình bày đã có

- Slide HTML có điều hướng và speaker notes: `docs/phase4-presentation.html`.
- PDF 9 trang đã render: `output/pdf/SmartFarmMini_Phase4_Presentation_FINAL.pdf`.
- Local Screen Capture source page: `docs/demo-assets/screen-capture-plant-demo.html` (editable, self-contained; browser acceptance pending).
- SVG diagrams: `docs/phase4-diagrams/`; requirement/evidence matrix: `docs/phase4-evidence-traceability.md`.
- Source bản nháp: `docs/project-report-draft.md`; checklist: `docs/demo-submission-checklist.md`.
- Không sửa HTML/PDF đã xác minh trong lần đồng bộ này. Cập nhật PDF chỉ sau khi có evidence mới và cần giữ file cũ làm bản archive.
