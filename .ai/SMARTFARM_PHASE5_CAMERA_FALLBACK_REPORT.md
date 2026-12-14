# Smart Farm Mini — Phase 5 Camera Fallback Report

**Ngày:** 08/12/2026

**Nhánh:** `integration/deadline-delivery`
**Mục tiêu:** bổ sung Screen Capture như nguồn demo phần mềm khi ESP32-CAM vật lý chưa sẵn sàng.

## Kết quả theo tiêu chí

| Tiêu chí | Trạng thái | Bằng chứng / giới hạn |
|---|---|---|
| `SCREEN_CAPTURE_IMPLEMENTED` | PASS | Component React gọi `getDisplayMedia` sau thao tác người dùng, tắt audio, giới hạn khoảng 12 FPS, preview cục bộ, chụp JPEG chỉ khi bấm nút; có xử lý hủy, lỗi, track kết thúc và cleanup khi dừng/unmount/đổi nguồn. |
| `SCREEN_CAPTURE_UNIT_TESTS` | PASS | Frontend **28 file / 157 test PASS**. Các test mock media API; không chứng minh picker hoặc chia sẻ màn hình thực tế. |
| `SCREEN_CAPTURE_BROWSER_VERIFIED` | BLOCKED | Browser MCP `tab list` từng trả về tab ứng dụng, nhưng lần thao tác tiếp theo báo không có kết nối Browser. Port `5173`, `5205`, `5206` đều không lắng nghe khi kiểm tra. Không khởi chạy ứng dụng với cấu hình DB Development mặc định. Chưa chọn nguồn qua native picker. |
| `SNAPSHOT_UPLOAD_VERIFIED` | PASS có giới hạn | Authenticated multipart endpoint, owner-scoped, kiểm tra camera bật/Monitoring, kích thước, marker/dimension và giải mã JPEG thực; private storage, tên file sinh phía server. Backend full tests **332 PASS / 27 SKIP / 0 FAIL**. SQL fixture riêng đã chạy **1/1 PASS**; đây là migration + persistence metadata, không phải Browser HTTP upload E2E. |
| `SNAPSHOT_GALLERY_VERIFIED` | NOT VERIFIED | Component gọi làm mới danh sách hiện hữu sau upload; chưa kiểm tra upload và ảnh xuất hiện trong gallery qua trình duyệt thật. |
| `CAMERA_OWNERSHIP_VERIFIED` | PASS qua code/test | Controller yêu cầu xác thực; service truy vấn camera theo owner hiện tại, trả NotFound khi không thuộc chủ sở hữu; có test cho quyền sở hữu và truy cập chéo. Chưa có Browser E2E. |
| `MEDIA_TRACK_CLEANUP_VERIFIED` | PASS qua mock tests | Test mock xác nhận stop, `ended`, unmount và đổi nguồn gọi `MediaStreamTrack.stop()`; chưa đo stream thật trong Chrome. |
| `EXISTING_CAMERA_REGRESSION` | PASS automated | Backend 332 PASS / 27 SKIP; Frontend 157 PASS, typecheck và build PASS. ESP32 camera vật lý chưa được chạy. |
| `PHYSICAL_ESP32_CAM_DEFERRED` | PASS | Không tiếp tục xử lý COM4; không flash hoặc thao tác phần cứng. Tích hợp camera vật lý vẫn chưa xác minh. |
| `ACADEMIC_DOCUMENTATION_UPDATED` | PASS có giới hạn | Cập nhật báo cáo dự thảo, checklist, traceability, sơ đồ, speaker notes, HTML presentation, `.ai/PROGRESS.md`, `.ai/BACKLOG.md`. Bản PDF/DOCX cũ chưa được tái tạo và vẫn là artifact cũ. |
| `LOCAL_COMMIT` | PASS | Source, tests và báo cáo đã được commit trên nhánh local `integration/deadline-delivery`; không push/PR. Một số artifact cũ, không liên quan vẫn untracked và được giữ nguyên ngoài commit. |

## Triển khai

- Thêm chế độ **“Nguồn chia sẻ màn hình — Chế độ demo”** trong trang camera. UI nêu rõ đây không phải ESP32-CAM và không cập nhật trạng thái online của camera vật lý.
- Stream được render trực tiếp trong trình duyệt; backend chỉ nhận ảnh JPEG do người dùng chủ động chụp. Không lưu video, không upload frame liên tục.
- Endpoint `POST /api/cameras/{id}/snapshots/upload` nhận multipart field `image`. API xác thực, kiểm tra quyền sở hữu và trạng thái Monitoring trước khi lưu. Metadata ghi `SCREEN_CAPTURE` và UTC; ảnh cũ mặc định là `PROVIDER_CAPTURE`.
- Thêm migration `20261208082437_AddCameraSnapshotCaptureSource` để lưu nguồn capture tương thích với snapshot cũ. Migration chỉ được áp dụng trong fixture LocalDB disposable, không áp dụng database thật.
- Ảnh bị giới hạn tối đa 5 MiB, kích thước cạnh tối đa 8192 và tổng pixel tối đa 40 triệu; sau preflight được giải mã grayscale bằng StbImageNext trước khi ghi. Giải mã dùng cùng semaphore singleton với quota/ghi file để chỉ có một buffer pixel đang được giải mã trong một tiến trình.
- Lưu file ngoài webroot, tên GUID do server sinh, kiểm tra JPEG thực, và xóa file tạm nếu lưu thất bại.

## Kiểm thử và xác minh

### Backend

- Lệnh: `dotnet test backend/SmartFarm.UnitTests/SmartFarm.UnitTests.csproj --no-restore`
- Kết quả chạy trong worktree này: **332 passed, 27 skipped, 0 failed**.
- Nhóm `PrivateCameraSnapshotStoreTests`: **5/5 PASS** sau thay đổi tuần tự hóa decode.
- Backend build hoàn thành như một phần của lần chạy test.
- Các 27 test skip gồm SQL fixture opt-in; riêng camera upload migration fixture đã được chạy trên database disposable có tên `SmartFarmDeadlineCameraUpload_20261208_47b0c3f98cfe47049ca34c720a4d04c2`: **1/1 PASS**, 12 migration records, migration mới và metadata provider/screen được xác nhận. Fixture được giữ lại; không xóa database. Không truy cập `SmartFarmMiniDb`, DB E2E cũ hoặc MQTT broker.

### Frontend

- `npm run test`: **28 file / 157 test PASS**.
- `npm run build`: **PASS**, trong đó chạy `typecheck` trước build.
- Build còn cảnh báo bundle chunk lớn hơn 500 kB; không chặn chức năng camera fallback.
- Test mock bao gồm cấp quyền/từ chối, preview, capture/upload, stop, track `ended`, cleanup, lỗi upload và nguồn camera hiện hữu.

### QA độc lập

- QA review độc lập xác nhận xác thực, owner scope, giới hạn ảnh, private storage, giải mã JPEG đầy đủ và semaphore giải mã.
- QA không thể tự chạy lại backend test/build hoặc LocalDB fixture trong môi trường của agent; kết quả execution QA là **BLOCKED**. Kết quả 332/27 và fixture 1/1 là bằng chứng chạy được trong worktree của developer/orchestrator, không gắn nhãn là independent rerun.
- `git diff --check`: PASS sau khi loại khoảng trắng cuối dòng trong phần báo cáo Phase 4 đã sửa.
- Browser E2E: **BLOCKED** do Browser MCP mất kết nối và dịch vụ localhost đều dừng.

## Bảo mật và ranh giới

- Không có screen stream gửi qua backend; chỉ ảnh do thao tác chụp rõ ràng mới được tải lên.
- Không bypass quyền chia sẻ của trình duyệt, không truy cập camera desktop tự động.
- Không thay đổi MQTT, DB thật, lệnh thiết bị, actuator hoặc firmware.
- Nguồn nội dung demo được gắn nhãn `LOCAL DEMO CONTENT · NOT ESP32-CAM FOOTAGE`.
- Rủi ro còn lại: request body đến giới hạn 5 MiB vẫn có thể được buffer đồng thời trước semaphore. Endpoint đòi đăng nhập và semaphore giới hạn bước decode pixel; nếu triển khai rộng hơn demo, nên bổ sung giới hạn concurrency/request rate.

## Còn lại trước khi demo

1. Kết nối lại Browser MCP và khởi chạy frontend/backend với database disposable cùng tài khoản/camera demo đã được tạo trong fixture.
2. Trong Chrome, tự chọn tab demo qua picker; kiểm tra preview thay đổi, chụp một ảnh và xác minh ảnh xuất hiện trong gallery.
3. Dừng chia sẻ và kiểm tra track đã kết thúc.
4. Tạo lại PDF/DOCX học thuật từ nội dung mới nếu các artifact đó cần nộp.
5. Camera ESP32-CAM vật lý: **DEFERRED / NOT VERIFIED**.

## Verdict

**Phần mềm Screen Capture: IMPLEMENTED; automated regression PASS.**

**Demo camera end-to-end trên trình duyệt: BLOCKED cho đến khi có Browser MCP và runtime isolated hoạt động.**
**Không được mô tả Screen Capture là footage từ ESP32-CAM.**

**ACTUATOR_CONTROL: NO-GO.**


## Phase 5 final acceptance addendum — 08/12/2026

The latest integrated evidence and final statuses are consolidated in `.ai/SMARTFARM_PHASE5_FINAL_ACCEPTANCE_REPORT.md`. The authenticated HTTP snapshot matrix passed against the isolated disposable runtime, including ownership denial and orphan-file compensation. Migration #8→#12 rehearsal passed on a restored disposable clone only; SmartFarmMiniDb was not accessed or changed. Browser MCP still could not complete native picker/preview/gallery acceptance after a bounded retry (first attempt from port 5292 was CORS-blocked; the correct 5173 origin then encountered bridge timeouts). Independent QA source review passed, but independent LocalDB/DBCC execution remains blocked.
