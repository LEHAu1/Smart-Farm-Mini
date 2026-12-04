# Smart Farm Mini — Sprint 3 Monitoring MVP Report

**Ngày:** 04/12/2026 (Asia/Saigon)
**Nhánh:** `feature/complete-sensor-integration`
**Baseline:** `develop` / PR #61 merge `3792fe72cf33435346dcb88b5249922576d1012a`

## Sprint 3A runtime recovery — cập nhật cuối ngày 04/12/2026

Phần trạng thái này thay thế các ghi chú BLOCKED cũ bên dưới về runtime, LocalDB và Browser MCP; các ghi chú cũ được giữ lại làm lịch sử của lần kiểm tra trước.

| Hạng mục | Kết quả mới nhất | Bằng chứng |
|---|---|---|
| Windows/LocalDB | **PASS** | Đã truy cập Windows host; LocalDB `MSSQLLocalDB` chạy dưới identity người dùng hiện tại. SQL identity là `LAPTOP-UKV16E8V\\LOCALDB#29367C74`, database `SmartFarmMiniDb`. Chỉ chạy SELECT; không migration hay ghi nghiệp vụ. |
| Migration/schema | **PASS — read-only** | Có đúng bảy migration IDs đã áp dụng, gồm lease migration. Không thay đổi schema trong Sprint 3A. |
| Backend regression | **PASS — 192 passed, 16 skipped, 0 failed** | Chạy `dotnet test --no-build --no-restore`; 16 opt-in SQL fixture tests được skip. Lần build/test có build trước đó vấp file lock trên assemblies đang được WebAPI đang chạy sử dụng; không dừng service. |
| Frontend regression | **PASS — 100/100** | Latest Sprint 3A suite; Device Detail focused tests 11/11, typecheck/build PASS. Vite vẫn có cảnh báo bundle chunk lớn. |
| Device Detail/runtime data | **PASS** | SELECT cuối lúc 14:33:35 UTC: FARM-ESP32-001 `IsOnline=1`, LastSeenAtUtc 14:33:35.453; AirTemperature 28.70°C, AirHumidity 71.70%, WaterLevel 100.00. Browser trước đó cho thấy Dashboard/Device Detail nhận dữ liệu mới không refresh và reload giữ timestamp. SoilMoisture chỉ còn reading cũ ngày 22/11, không có mẫu calibrated mới; UI báo “Chưa hiệu chuẩn”. WaterTemperature “Chưa tích hợp”. |
| Command history/runtime | **PASS — read-only** | UI hiển thị năm lệnh lịch sử là hết hạn; SELECT cuối xác nhận 5 lệnh Status=Pending, 5/5 hết hạn, max attempts=0. Trước đó cả năm lease trống. Không tạo, sửa, claim hay publish lệnh. UI không khẳng định ACK/hoàn tất là bằng chứng bơm chạy. |
| Runtime health/safety | **PASS** | Đọc lại `/health/live` và `/health/ready`: `SmartFarmMiniDb` Ready, MQTT Connected, telemetry subscription `GrantedQoS1`, `telemetryReady=true`; command creation=false, dispatch=false, ACK subscription=false. Backend 5205 (PID 10456), frontend 5173 (PID 3624) đang chạy; không restart. |
| Browser/auth acceptance | **PASS, có phân biệt nguồn bằng chứng** | Browser MCP trong phiên đã xác minh Device Detail, Commands, SignalR realtime và refresh persistence. Fresh login ở tab riêng được operator xác nhận sau khi tự nhập thông tin; không thu thập credential. Logout/protected-route trước đó có acceptance 14/14 ngày 04/12 trong `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`. Chrome trust bridge hiện không khả dụng nên không lặp lại logout ở lượt cuối. |
| Independent QA | **PASS — source/test review** | QA độc lập review identity filtering, expiry semantics, không coi attempts/lease là publish proof, không có thay đổi backend/schema/actuator. QA rerun source/frontend suite; runtime/SQL được xác minh riêng trong phiên này, không ghi nhận QA subagent đã tái chạy chúng độc lập. |
| EF Status sentinel follow-up | **INVESTIGATED — source only** | EF warning do database default Pending=1 khác CLR enum sentinel 0; constructor khởi tạo `Pending` tường minh. Chưa đổi mapping/schema và chưa tạo migration; giữ lại để review riêng trước khi phát triển actuator control. |

**Kết luận:** `SPRINT_3A_SOFTWARE_COMPLETE: YES`; `SPRINT_3A_READY_FOR_PR: YES` (software-only). `SPRINT_3B_PHYSICAL_CALIBRATION: DEFERRED`; `MONITORING_MVP_COMPLETE: NO`; `ACTUATOR_CONTROL: NO-GO`. Credential exposure lịch sử vẫn là rủi ro được operator báo đã rotate, chưa independently verified với IdP.

## Historical checkpoint before Sprint 3A runtime recovery (superseded)

Các kết quả BLOCKED trong phần này là snapshot trước khi Windows/LocalDB và runtime được phục hồi; bảng Sprint 3A ở đầu báo cáo là trạng thái mới nhất.

| Hạng mục | Kết quả | Bằng chứng / giới hạn |
|---|---|---|
| Device Detail implementation | **PASS — source/tests** | Đọc thiết bị thuộc danh sách của tài khoản, gọi latest theo ID, lọc API/SignalR theo ID, có loading/error/empty/stale/offline và sensor states. 11 test Device Detail PASS. |
| Device Detail runtime acceptance | **BLOCKED** | Chưa đối chiếu giá trị FARM-ESP32-001 giữa Browser, API và SQL trong lượt này. Browser MCP trust bridge không hoạt động; LocalDB connect timeout. |
| Command status implementation | **PASS — source/tests** | Pending còn hạn / hết hạn được tách bằng `now >= ExpiresAtUtc`; attempt count/lease không tạo nhãn “Đang gửi”. Full frontend regression PASS. Không sửa dữ liệu đã lưu. |
| Command history runtime acceptance | **BLOCKED** | Chưa xác minh năm hàng thật trên giao diện trong phiên này. Backend/DB preflight không truy cập được; không thay đổi command nào. |
| Backend SoilMoisture contract | **PASS — source review** | Enum, giới hạn 0–100, persistence, deduplication, latest/history, SignalR và device filtering đã có; không phát hiện thiếu chức năng, không sửa backend/migration. |
| Soil calibration software | **PASS — source/build** | GPIO34, ADC 12-bit, trung bình 8 mẫu, hai chiều polarity, clamp 0–100; calibration thiếu/sai chỉ log ADC thô, không publish tỷ lệ giả. PlatformIO build-only PASS. Host C++ test executable không chạy được vì compiler không có sẵn. |
| Soil calibration physical | **BLOCKED** | Operator báo chưa thể lấy mẫu. Không có endpoints thực nghiệm, không đổi local config và không flash. |
| Soil telemetry E2E | **BLOCKED** | Cần số đo thật, cấu hình được duyệt, firmware được flash riêng và dữ liệu mới qua MQTT/API/SQL/UI. |
| Browser acceptance | **BLOCKED** | In-app browser báo bridge chưa được trust; không bypass hạn chế và không dùng browser thay thế. |
| Actuator control | **NO-GO** | Không publish command, không flash, không vận hành relay/bơm. |

## Root causes

1. `DeviceDetailPlaceholder` trước đây chỉ render trang placeholder; không tải thiết bị theo route hay gọi API latest, nên trang chi tiết báo chưa có dữ liệu dù Dashboard/SQL có readings.
2. Trang Commands ánh xạ mọi trạng thái `Pending` thành “Đang gửi...”, bỏ qua expiry; điều này nhầm lẫn trạng thái đang chờ với trạng thái đã hết hạn.
3. SoilMoisture không thiếu backend support. Firmware đã có logic calibration fail-closed từ Sprint 2, nhưng chưa có cặp ADC khô/ẩm đo trong đất.

## Thay đổi đã thực hiện

- `frontend/smartfarm-web/src/pages/Devices/DeviceDetailPlaceholder.tsx`: tải danh sách thiết bị thuộc tài khoản, tải readings cho thiết bị đúng route, kiểm tra ID ở response và SignalR; xử lý đổi thiết bị, offline/stale, missing data, unsupported WaterTemperature, lỗi và retry; giữ readings gần nhất khi thao tác refresh lỗi.
- `frontend/smartfarm-web/src/pages/Devices/DeviceDetailPlaceholder.test.tsx`: 11 ca cho loading, latest success, empty, error, owner/device filtering, API identity mismatch, realtime identity, timestamp, refresh persistence/failure, device switching, offline và retry.
- `frontend/smartfarm-web/src/services/command-effective-status.ts` và test: trạng thái hiển thị được tính theo UTC; đúng tại thời điểm expiry (`now >= expiry`) là expired; expiry trống/sai không tự kết luận hết hạn; attempt count không phải bằng chứng dispatch.
- `frontend/smartfarm-web/src/pages/Commands/index.tsx`, `src/types/command.ts`, `src/pages/Commands/Commands.test.tsx`: hiển thị “Chờ xử lý” / “Đã hết hạn”, ngày hết hạn và thông báo “đã tạo/đang chờ dispatcher”, không tuyên bố publish thành công.
- `firmware/esp32-controller/telemetry/README.md`: sửa mô tả cũ về command/ACK để khớp `TelemetryOnly=true`; thêm quy trình lấy mẫu ADC chỉ đọc và cảnh báo kiểm tra điện áp/wiring trước khi nối GPIO34.
- Cập nhật `docs/telemetry-only-demo.md`, `.ai/PROGRESS.md`, `.ai/BACKLOG.md` và báo cáo này.

Không sửa backend, firmware source, database/schema, MQTT credentials/ACL hoặc local `config.h`.

## Command status semantics

`Pending` còn hạn được gọi là “Chờ xử lý”; `Pending` có `ExpiresAtUtc` với `now >= expiry` được gọi là “Đã hết hạn”. `DispatchAttemptCount` hoặc lease không chứng minh broker/device đã nhận lệnh, vì vậy không dùng chúng để hiển thị “Đang gửi”.

Backend domain phân biệt `Acknowledged` (ESP32 đã nhận lệnh) với `Completed` (lệnh được báo hoàn thành). UI giữ ACK là “Đã nhận (ACK)” và Completed là “Hoàn thành”; không đổi ACK thành khẳng định bơm đã chạy. Đây là cách trình bày bảo toàn ranh giới giữa tạo lệnh, dispatch, ACK và thực thi vật lý. Không thể xác minh năm hàng hiện tại qua UI/DB trong phiên này.

## Soil moisture findings and sampling

- Source cho thấy YL-38 AO dự kiến vào GPIO34, ADC 12-bit, tám lần đọc trung bình. `soil_moisture_calibration.h` chấp nhận endpoints khác nhau trong 0–4095, hỗ trợ polarity tăng/giảm và clamp về 0–100.
- Khi endpoint thiếu/sai, serial chỉ in raw ADC và không enqueue/publish `SoilMoisture`. `config.example.h` dùng sentinel không hợp lệ. `config.h` được Git ignore; không đọc hoặc in nội dung file này.
- Build PlatformIO `run -e esp32dev`: **PASS**, build-only. RAM: **47,088 / 327,680 bytes (14.4%)**. Flash: **913,885 / 1,310,720 bytes (69.7%)**. Không upload.
- PlatformIO host-side C++ test suite chưa thực thi: môi trường không có `g++`, `clang++` hoặc `cl`. Firmware compile thành công nhưng không thay thế chạy test helper.
- Operator cho biết hiện chưa thể lấy mẫu. Chưa đo điện áp AO và chưa xác minh wiring thật tại bàn; tài liệu chỉ ghi cấu hình dự kiến. Không dùng phép nhúng probe vào nước làm endpoint ẩm.
- Khi có thể lấy mẫu: giữ cùng probe/độ sâu/đất/độ nén; ghi tối thiểu 30 giá trị `YL-69 raw ADC diagnostic` trong đất khô đại diện và 30 giá trị trong đất ẩm có kiểm soát. Mỗi dòng đã là trung bình 8 lần đọc ADC. Không chạm relay/bơm. Gửi kèm điều kiện lấy mẫu để tính min, max, mean, median, standard deviation, polarity, span và độ nhiễu. Nếu endpoint separation thấp, cần một phiên lấy mẫu khác; không tự đặt endpoint.

## Historical test/QA snapshot before Sprint 3A runtime recovery (superseded)

| Kiểm tra | Kết quả |
|---|---|
| Independent frontend focused Device Detail | **11/11 PASS** |
| Independent full frontend Vitest | **100/100 PASS**, 19 files |
| Frontend typecheck | **PASS** |
| Frontend production build | **PASS**; Vite vẫn cảnh báo chunk lớn hơn 500 kB |
| `git diff --check` | **PASS** trước khi hoàn tất tài liệu; sẽ kiểm tra lại trước commit |
| PlatformIO `run -e esp32dev` | **PASS**, build-only, không flash |
| Backend regression rerun | **NOT VERIFIED / BLOCKED**: lần chạy `dotnet test` đầu bị registry access của .NET CLI; khi tắt telemetry, build/test target exit 1 không có lỗi compiler/test được báo; chạy `--no-build` vào testhost nhưng không có output và phải dừng. Không tính là test PASS. Backend source không đổi; baseline trước đó là 208/208. |
| SQL integration / database check | **NOT RUN / BLOCKED**: LocalDB `sqlcmd` login timeout. Không đọc/ghi database trong lượt này. |
| Browser MCP | **BLOCKED**: browser bridge trả `browser-client is not trusted`; không bypass. |

Independent QA rerun xác nhận frontend 100/100, typecheck và build PASS; xem xét source xác nhận identity filtering, giữ giá trị sau lỗi refresh, expiry boundary và không coi lease/attempt là publish proof. QA không thực thi database, browser runtime, broker hoặc phần cứng.

## Giới hạn và bước còn lại

1. Lấy 30+ ADC samples trong mỗi môi trường đất khô và ẩm có kiểm soát; kiểm tra điện áp AO và wiring thật.
2. Tính và review endpoint thực nghiệm; chỉ sau đó xin duyệt áp dụng endpoints vào ignored local `config.h`.
3. Xin phê duyệt riêng trước khi flash. Sau flash, xác minh SoilMoisture thật từ serial/MQTT đến Backend, SQL, Dashboard và Device Detail.
4. Khôi phục quyền truy cập an toàn tới LocalDB và Browser MCP để xác minh Device Detail/command history trên Development; không dùng command test thật.
5. Điều tra VSTest/testhost trong môi trường Windows được cấp quyền và chạy Backend regression độc lập.

## Historical verdicts before Sprint 3A runtime recovery (superseded)

- **DEVICE_DETAIL: BLOCKED** — implementation 11 tests PASS; runtime API/SQL/Browser matching chưa được xác minh.
- **COMMAND_STATUS_PRESENTATION: BLOCKED** — mapping/tests có trong frontend; chưa xác minh năm record hiển thị trên runtime, không sửa các record.
- **SOIL_CALIBRATION_SOFTWARE: PASS** — source review và build-only PASS; host helper tests chưa chạy.
- **SOIL_CALIBRATION_PHYSICAL: BLOCKED**.
- **SOIL_TELEMETRY_E2E: BLOCKED**.
- **BROWSER_ACCEPTANCE: BLOCKED**.
- **MONITORING_MVP_COMPLETE: NO**.
- **READY_FOR_PR: NO** — cần hoàn tất browser/runtime acceptance và physical calibration; không push hoặc mở PR.
- **ACTUATOR_CONTROL: NO-GO**.

## Git delivery

- Các commit local trên `feature/complete-sensor-integration`:
  - `aa5272e` — `fix(frontend): integrate device detail telemetry`
  - `4a0b2a5` — `fix(commands): present expired pending commands accurately`
  - `0444260` — `docs: record sprint 3 monitoring acceptance`
- Không push, không tạo PR và không merge.
- `git diff HEAD --check`: PASS.
- Khi chốt báo cáo, working tree chỉ còn một untracked diagnostic tạm `.ai/sprint3-dotnet-test-diag.tmp` tạo bởi lần chạy `dotnet test -v:diag` bị chặn. File đang bị process khác giữ mở; thao tác xóa bị hệ điều hành từ chối nên không được force-delete. File này không được stage/commit và cần được dọn sau khi tiến trình giữ handle đóng.
