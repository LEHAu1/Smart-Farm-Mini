# Smart Farm Mini — Sprint 5A Camera Monitoring Software MVP

**Ngày:** 05/12/2026
**Branch:** `feature/camera-monitoring`
**Base:** `f746c060fb6959928c0d2f09130ff94d5ac16d57`

## Tóm tắt

Đã tích hợp nền tảng giám sát camera ở mức software MVP: camera độc lập với thiết bị telemetry, API và truy vấn theo owner, provider ESP32-CAM được cấu hình phía máy chủ, lưu snapshot riêng tư, giao diện quản lý/xem camera, và firmware tham chiếu AI Thinker ESP32-CAM. Camera mặc định tắt. Không chạy migration trên `SmartFarmMiniDb`, không kết nối MQTT, không gửi lệnh, không flash thiết bị. Chưa có bằng chứng camera vật lý hoạt động.

## Trạng thái yêu cầu

| Hạng mục | Kết quả | Bằng chứng / giới hạn |
|---|---|---|
| `CAMERA_DOMAIN_COMPLETE` | PASS | Camera, snapshot metadata, trạng thái, soft delete, owner và liên kết thiết bị cùng owner. |
| `CAMERA_API_COMPLETE` | PASS (source + automated tests) | API authenticated tại `/api/cameras`; truy vấn và snapshot theo owner; Browser/runtime API acceptance chưa chạy. |
| `CAMERA_FRONTEND_COMPLETE` | PASS (automated tests/build) | Protected list/detail, CRUD, status, live-view lifecycle, snapshots, Dashboard card; synthetic provider có nhãn test rõ ràng. |
| `CAMERA_SECURITY_QA` | PASS (source review/tests) | Allowlist địa chỉ IPv4 private dạng literal; redirect tắt; token cấu hình phía server; request/image/stream/storage bounds; owner checks; không lộ URL/token. HTTP camera chỉ phù hợp LAN tin cậy. |
| `CAMERA_MIGRATION_REHEARSAL` | PASS | Opt-in SQL test trên disposable LocalDB `SmartFarmMini_CameraTest_df8d6ab95df34350a36e164aa349367e`; chạy 9 migrations, kiểm tra persistence, owner-composite FK, rollback/reapply. Database được giữ lại để audit. |
| `CAMERA_FIRMWARE_BUILD` | PASS | PlatformIO AI Thinker ESP32-CAM build thành công; QA độc lập build lại thành công. Không flash. |
| `SIMULATED_CAMERA_RUNTIME` | PASS (provider-level) | Synthetic provider chỉ đăng ký khi `Testing` và `EnableTestProvider=true`, ảnh có nhãn, status không bao giờ báo camera vật lý Online. Chưa chạy end-to-end qua ứng dụng trình duyệt. |
| `BACKEND_REGRESSION` | PASS | Backend: 248 passed, 21 skipped, 0 failed. Build thành công. Có cảnh báo NU1900 do không truy cập được NuGet vulnerability feed. |
| `FRONTEND_REGRESSION` | PASS | 139 tests / 25 files passed; typecheck và production build passed. Build còn cảnh báo chunk lớn 3D có sẵn. |
| `BROWSER_ACCEPTANCE` | BLOCKED | In-app Browser MCP báo native pipe bridge chưa trusted. Không bypass trust boundary. |
| `INDEPENDENT_QA` | PARTIAL | Firmware được QA độc lập build/review PASS. Backend source/security review độc lập đang hoàn tất; rerun testhost độc lập bị khóa bởi API process giữ DLL, lần thử output tạm không có diagnostic và lần `--no-build` treo. Frontend regression được chạy lại trong phiên tích hợp. |
| `PHYSICAL_CAMERA_VERIFIED` | NOT VERIFIED | Chưa xác nhận có phần cứng ESP32-CAM/OV2640; không flash hoặc mở stream camera thật. |
| `LIVE_DB_MIGRATION_APPLIED` | NO | Migration chỉ tồn tại trong source và disposable fixture; chưa áp lên database dùng chung hoặc `SmartFarmMiniDb`. |
| `SPRINT_5A_COMPLETE` | NO — phần mềm đã sẵn sàng, Browser acceptance còn BLOCKED | Hoàn tất code, tests và tài liệu. Đóng sprint sau Browser acceptance trên fixture/test provider và QA testhost độc lập. |
| `SPRINT_5B_READY` | CONDITIONAL | Có thể bắt đầu sau khi có camera board, mạng LAN tin cậy và hoàn thành browser/API acceptance. |
| `SPRINT_3B_PHYSICAL_CALIBRATION` | NOT REASSESSED | Ngoài phạm vi camera sprint này. |
| `ACTUATOR_CONTROL` | NO-GO | Không thay đổi điều khiển bơm/relay; không gửi lệnh. |

## Kiến trúc và API

- Thực thể `Camera` riêng, không tái sử dụng `Device` làm camera; camera có thể liên kết tùy chọn tới thiết bị của cùng owner.
- `CameraSnapshot` chỉ lưu metadata và tên file do server sinh. JPEG được lưu ngoài web root và không nằm trong SQL Server.
- Các route gồm `GET /api/cameras/providers`, danh sách/phân trang, `GET/POST/PUT/DELETE /api/cameras`, `GET /{id}/status`, `GET /{id}/stream`, `POST /{id}/snapshots`, danh sách snapshot và lấy JPEG theo `snapshotId`.
- Client chỉ chọn `providerKey` do server công bố; không gửi URL hay camera credential. Tạo camera mặc định disabled.
- `SyntheticTest` chỉ bật trong environment `Testing` cùng cờ `CameraMonitoring:EnableTestProvider=true`; cả appsettings mặc định và Development đều để feature/test provider tắt.

## Migration và dữ liệu

Migration source: `20261205100738_AddCameraMonitoring`. Tạo `Cameras`, `CameraSnapshots`, chỉ mục phân trang và khóa ngoại tổng hợp `(AssociatedDeviceId, OwnerId)` để ngăn liên kết thiết bị khác chủ. SQL integration test áp dụng toàn bộ 9 migrations trên database LocalDB mới có tên ngẫu nhiên, kiểm tra schema/persistence, vi phạm owner FK, rollback về migration trước rồi apply lại. Fixture được giữ lại; không có thao tác trên database thật hoặc các E2E database khác.

Không chạy `dotnet ef database update` ngoài fixture; không xóa dữ liệu hay database fixture.

## Bảo mật và cấu hình

- `CameraMonitoring:Enabled=false`, `EnableTestProvider=false`, allowlist/provider trống trong cấu hình mặc định và Development.
- Provider HTTP chỉ nhận IPv4 private literal được operator allowlist chính xác; loại hostname, public, loopback, link-local và URL/path không hợp lệ; redirect không theo.
- Bearer token lấy từ cấu hình máy chủ, tối thiểu 32 ký tự; không lưu trong entity/DTO/log. Scanner trên 47 file thay đổi và mới thêm phát hiện 0 hardcoded-secret candidate sau khi phân loại dòng config binding.
- Snapshot là JPEG giới hạn kích thước; tên file GUID; lưu atomic; quota đầy thì trả lỗi, không xóa lịch sử cũ. Stream giới hạn concurrency, thời gian và bytes; client disconnect giải phóng lease.
- ESP32-CAM tham chiếu dùng HTTP Bearer, không TLS. Chỉ dùng trên LAN riêng tin cậy, không mở port internet/router. Đây không phải triển khai camera public/production.

## Kiểm thử và QA

- Backend full: `248 passed, 21 skipped, 0 failed`.
- Backend focused camera: `16 passed, 1 skipped` (SQL fixture bị skip mặc định; đã chạy riêng theo opt-in và đạt `1/1`).
- SQL fixture: `1/1` PASS, LocalDB disposable nêu trên; 9 migrations, persistence, FK owner, rollback/reapply.
- Frontend: `139 passed` / 25 files; `npm run typecheck` PASS; `npm run build` PASS. Có cảnh báo chunk `SylvaLivingWorldScene`/Three.js lớn, là cảnh báo bundle hiện hữu.
- Firmware: PlatformIO build PASS; QA độc lập build PASS. Không flash.
- `git diff --check`: PASS; chỉ cảnh báo chuyển đổi LF/CRLF của Git cho một số file Markdown.
- QA rerun Backend độc lập bị BLOCKED bởi process WebAPI đang giữ DLL và testhost timeout; không dừng tiến trình. Báo cáo Backend full suite là bằng chứng lần chạy của implementation agent, không giả làm rerun độc lập.
- Browser MCP: BLOCKED do Chrome/in-app browser bridge chưa trusted; không dùng công cụ thay thế để vượt ranh giới trust.

## Files đã thay đổi

- Backend: domain `Camera`/`CameraSnapshot`, enum trạng thái, DTO/service contracts, `CameraService`, controller, provider registry/provider, private snapshot store, EF configurations/repository/context/DI, migration + model snapshot, appsettings mặc định/Development, unit và SQL integration tests.
- Frontend: route/layout/navigation/translations, Dashboard camera card, camera service/types, trang danh sách/chi tiết, MJPEG stream, tests; có nhãn rõ synthetic test provider.
- Firmware: `firmware/esp32-camera` gồm PlatformIO config, AI Thinker pin mapping, Wi-Fi/camera recovery, authenticated bounded snapshot/stream/status endpoints, ignored local secrets example, README.
- Tài liệu: `README.md`, `docs/frontend-api-mapping.md`, `.ai/BACKLOG.md`, `.ai/PROGRESS.md` và báo cáo này.

Không đưa build output, database file, credentials hoặc ảnh camera riêng tư vào thay đổi.

## Hạn chế và bước kế tiếp

1. Khởi chạy ứng dụng bằng test host + disposable database và hoàn tất Browser MCP acceptance khi bridge được trust; test các route, camera CRUD, snapshot, offline/retry, Dashboard và không có API 500/React exception.
2. Hoàn tất rerun Backend độc lập trong môi trường không bị process giữ DLL; chỉ cần focused suite nếu không có source thay đổi sau lần full suite.
3. Với Sprint 5B: xác nhận board AI Thinker/OV2640, nguồn cấp ổn định, USB-to-serial, cấu hình token ngoài Git; thử trên LAN kín và kiểm tra ảnh/status/stream thực tế. Chỉ flash sau phê duyệt riêng.
4. Không áp migration lên `SmartFarmMiniDb` nếu chưa có phê duyệt riêng.

## Local delivery

Đã tạo local commits theo nhóm logic:

- `7d6c6ff` — `feat(camera): add secure camera monitoring API`
- `1ee6aef` — `feat(frontend): add camera monitoring experience`
- `e1d1417` — `feat(firmware): add ESP32-CAM reference firmware`
- Commit hiện tại chứa tài liệu, README/API mapping và cập nhật Backlog/Progress.

Working tree sạch. Chưa push, mở PR hoặc merge. Verdict tổng thể: **SOFTWARE MVP IMPLEMENTED; SPRINT 5A CLOSURE BLOCKED BY BROWSER ACCEPTANCE AND INDEPENDENT BACKEND TEST RERUN**.

## Deadline delivery update — 07/12/2026

### Camera API runtime QA on isolated fixture

A separate runtime run used the unique disposable LocalDB SmartFarmMini_CameraRuntime_20261207_757BAD8, ASP.NET environment Testing, dedicated localhost port 5291, MQTT disabled, command creation/dispatch disabled, and only the explicitly labeled SyntheticTest provider. No live camera, MQTT broker, or hardware was contacted.

The first runtime attempt exposed a real API defect: ASP.NET Core 10 rejected record validation metadata attached to generated properties for CameraCreateRequest/CameraUpdateRequest. The runtime returned HTTP 400 with a framework validation-metadata exception before camera creation.

Fixed in e3ebce2 (fix(camera): attach validation to record parameters) by targeting DataAnnotations at positional record constructor parameters. Added CameraRequestValidationMetadataTests; local and independent QA focused tests both passed 2/2.

Independent runtime retest on the fixture then verified:
- Health database identity exact; state Ready; MQTT Disabled; commandCreationEnabled=false, commandDispatchEnabled=false.
- Fresh account registration/login PASS (test secrets/tokens remained in process memory).
- Authenticated synthetic provider listing PASS.
- Camera creation returned 201 and defaulted disabled.
- Enabling camera and status check completed; synthetic provider correctly reported Offline.
- Invalid provider key returned HTTP 400 as validation response.
- Cross-owner camera read returned 404.
- Snapshot capture returned 201; gallery contained one snapshot; retrieval returned image/jpeg (476 bytes).
- Read-only SQL counts in the same fixture: 2 test cameras, 1 snapshot.
- Test API was stopped gracefully. No database other than the named disposable fixture was queried or modified.

dotnet test emitted NU1900 because NuGet vulnerability metadata was unavailable; tests and builds used already restored packages.

### Remaining camera release checks

Browser MCP remains BLOCKED by its untrusted Chrome/native bridge. Physical ESP32-CAM is NOT VERIFIED. The operator confirmed ESP32-CAM and programmer are available; this is availability only, not authorization to flash. Camera firmware build is existing evidence, not evidence of the board currently operating.

The first dotnet run test launch applied launchSettings.json and selected Development/port 5205. It was stopped without API requests. Retest used the compiled DLL directly in Testing on port 5291 and verified the disposable DB in /health/ready.

**Camera runtime API: PASS on synthetic disposable fixture. Browser acceptance: BLOCKED. Physical camera: NOT VERIFIED.**
