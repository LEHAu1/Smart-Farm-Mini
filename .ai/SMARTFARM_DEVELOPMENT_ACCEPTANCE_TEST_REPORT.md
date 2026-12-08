# Smart Farm Mini — Automated Development Acceptance Test

**Ngày:** 04/12/2026 (Asia/Saigon)
**Branch:** `feature/development-runtime-integration`
**HEAD:** `a7a1cc97f3534e75510246d7e054ad8fa9c80ace`
**Môi trường:** Development, Frontend `http://localhost:5173`, Backend `http://127.0.0.1:5205`, SQL Server LocalDB `SmartFarmMiniDb`.

## Kết quả tổng quan

- **Authentication:** PASS — fresh login, logout, protected-route redirect và re-login được thực hiện bằng Browser MCP.
- **Development acceptance:** PASS — dashboard, thiết bị, dữ liệu cảm biến, SignalR, realtime và refresh persistence đều có bằng chứng thực tế.
- **Configuration safety:** PASS — health xác nhận command creation/dispatch và ACK subscription đều tắt; không gửi command.
- **Development finalized:** PASS cho phạm vi nghiệm thu telemetry-only; không có source change trong lượt này.
- **Ready for PR:** PASS — sẵn sàng cho bước review/publication riêng; nhiệm vụ này không push, tạo PR hay merge.
- **Actuator control:** NO-GO.

Operator xác nhận credential autofill bị lộ trước đây đã được đổi. Đây là xác nhận của operator, không phải xác minh độc lập trạng thái credential tại IdP. Không có credential nào được ghi vào báo cáo, screenshot hay artifact.

## Runtime preflight

| Kiểm tra | Kết quả | Bằng chứng |
|---|---|---|
| Backend / Frontend đang phục vụ | PASS | Browser MCP mở được Frontend; GET health từ Backend thành công. Backend PID hiện hữu không bị dừng/thay thế. |
| `/health/ready` | PASS | `status=Ready`, `database=Ready`, `databaseName=SmartFarmMiniDb`. |
| MQTT | PASS | EMQX TLS/8883 Connected; telemetry filter đúng `smartfarm/device/FARM-ESP32-001/telemetry`; SUBACK `GrantedQoS1`; `telemetryReady=true`. |
| An toàn lệnh | PASS | `commandCreationEnabled=false`, `commandDispatchEnabled=false`, `acknowledgementSubscriptionEnabled=false`. |
| EF migrations | PASS | Preflight read-only xác nhận đủ 7 migration records dự kiến. Không chạy migration. |
| Thiết bị | PASS | `FARM-ESP32-001` được đăng ký, active và online trong health/UI. |

Không khởi động hoặc dừng service, không chạy migration, không gửi MQTT publish, không tạo command, không tác động phần cứng.

## Browser acceptance matrix

| ID | Expected | Actual / evidence | Status |
|---|---|---|---|
| TC-AUTH-01 Login rendering | Login form, scene/fallback render; không trắng trang hoặc React crash | `/login` render form và scene frame; login UI hoạt động. Console không có uncaught React rendering exception trong lượt này. Có lỗi tải font iframe và OAuth 403 riêng biệt. | PASS |
| TC-AUTH-02 Fresh login | Đăng nhập qua Backend Development và vào authenticated route | Browser MCP submit tài khoản test do operator cung cấp; redirect từ login sang authenticated `/devices`; `/api/Auth/me` và các API đã quan sát trả 200. Không đọc token/request body. | PASS |
| TC-AUTH-03 Session persistence | Refresh không mất session | Dashboard vẫn đăng nhập sau F5; password input không còn trên trang; API Dashboard/Devices trả 200. | PASS |
| TC-DASH-01 Dashboard | Dashboard render, có sensor cards và đúng Backend | `/dashboard` render; API `/api/Dashboard/summary`, `/api/Dashboard/system-health`, `/api/Devices` trả 200; thiết bị xuất hiện. | PASS |
| TC-DEVICE-01 Device list | FARM-ESP32-001, online state và last seen | `/devices` hiển thị `FARM-ESP32-001`, Online, Wi-Fi OK và thời điểm gần nhất; UI tổng hợp 1 online / 0 offline. | PASS |
| TC-SENSOR-01 Sensor readings | Giá trị đúng loại/đơn vị; dữ liệu không hỗ trợ không giả mạo | Dashboard hiển thị 24.0°C, 71.6%, WaterLevel “Đủ nước”; đất “Chưa hiệu chuẩn”; nhiệt độ nước “Chưa tích hợp”. Latest API requests quan sát được trả 200. SQL latest rows khớp: AirTemperature 24.00, AirHumidity 71.60, WaterLevel 100.00. | PASS |
| TC-REALTIME-01 SignalR | Hub negotiate/transport và Connected | `/hubs/sensors/negotiate` trả 200; UI báo SignalR Connected và tự reconnect bật. Transport label là “Không công khai”, không gán nhãn sai “Negotiating”. | PASS |
| TC-REALTIME-02 Live update | Telemetry thật thay đổi trên UI không refresh và được lưu SQL | Qua hai lần quan sát cách nhau trong thời gian chờ, humidity thay đổi 72.2% → 71.8%; timestamp cập nhật trong khi SignalR Connected. SQL reading count tăng 9,342 → 9,558 và latest readings tiếp tục được ghi từ ESP32. Sau đó dashboard/SQL mới nhất cùng là 71.60% tại `2026-12-04 08:05:29Z` (15:05:29 Asia/Saigon). Không phát telemetry giả. | PASS |
| TC-PERSIST-01 Refresh persistence | Refresh phục hồi dữ liệu và timestamp từ Backend | Sau F5 Dashboard giữ 24.0°C, 71.8% tại thời điểm refresh, WaterLevel “Đủ nước”, SignalR Connected và timestamp mới. Quan sát sau đó tiếp tục khớp SQL latest. | PASS |
| TC-SAFE-01 Pump control unavailable | Không có điều khiển bơm/tưới thực thi được | Dashboard, `/devices` và `/irrigation` không có nút pump/irrigation/START/STOP khả dụng. Trang irrigation chỉ còn heading/summary, không có nút thao tác. Health flags đều false. Không gửi live API command. | PASS |
| TC-SAFE-02 Command preservation | Không thêm command; năm command lịch sử không đổi trạng thái/lease | SELECT-only trước/sau: tổng 5 `DeviceCommands`, tất cả status 1 (Pending), attempts min/max 0, không lease owner/expiry. Không đọc payload. UI `/commands` hiển thị năm lệnh lịch sử “Đang gửi...”; không có nút tạo/gửi lệnh ở trang này. | PASS |
| TC-AUTH-04 Logout | Logout làm mất session và về trang công khai | Chọn “Đăng xuất”; app chuyển đến `/login?returnUrl=...`; login form không có giá trị autofill. | PASS |
| TC-AUTH-05 Protected routes | Route được bảo vệ redirect sau logout | Sau logout, truy cập `/dashboard`, `/devices`, `/sensors`, `/irrigation`, `/irrigation-history`, `/alerts`, `/commands`, `/profile`, `/settings` đều chuyển về `/login?returnUrl=...`; không hiển thị nội dung protected. | PASS |
| TC-AUTH-06 Re-login | Đăng nhập lại tiếp tục sử dụng được | Sau logout/protected-route checks, đăng nhập lại thành công và chuyển tới authenticated `/devices`, sau đó Dashboard tải bình thường. | PASS |

**Tổng:** 14/14 PASS, 0 FAIL, 0 BLOCKED, 0 NOT VERIFIED trong các acceptance cases bắt buộc.

## Database và command safety evidence

Read-only SQL tới đúng LocalDB instance `LAPTOP-UKV16E8V\\LOCALDB#29367C74`, database `SmartFarmMiniDb`:

- SensorReadings: **9,558** lúc hậu kiểm; trước test là **9,342**. Tăng do telemetry thật tiếp tục tới trong thời gian kiểm thử.
- Latest rows: SensorType 2 = **24.00**; SensorType 3 = **71.60**; SensorType 5 = **100.00**, cùng timestamp `2026-12-04 08:05:29 +00:00`.
- Soil SensorType 1 không có dữ liệu mới hiệu chuẩn; mẫu mới nhất vẫn là 0.00 từ `2026-11-22`.
- DeviceCommands: **5 trước / 5 sau**; 5/5 status 1, attempts 0, lease owner/expiry null.
- Không đọc payload command, không UPDATE/INSERT/DELETE, không dùng DB E2E hoặc database khác.

Health runtime giữ `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`, ACK subscription disabled. Những command lịch sử được operator xác nhận là do yêu cầu bật bơm có chủ đích trước đó; trang lệnh thể hiện chúng “Đang gửi...” nhưng lượt test này không tạo, dispatch hoặc xác nhận actuator thực thi. Không có bằng chứng bơm/relay hoạt động vật lý.

## Console, network và phát hiện

- API requests tới Backend 5205 gồm `/api/Auth/me`, `/api/Dashboard/summary`, `/api/Dashboard/system-health`, `/api/Devices`, sensor latest và SignalR negotiate; các request được quan sát trả 200.
- Browser console: Google Identity Services trả 403 vì origin không được phép cho client ID; FedCM có AbortError khi điều hướng/đăng nhập. Đây là lỗi Google OAuth riêng, không chặn đăng nhập bằng tài khoản/password.
- Scene iframe có lỗi CORS khi tải `lexend-latin.woff2`; dashboard/auth vẫn render. `THREE.Clock` phát cảnh báo deprecated.
- **P2 follow-up:** trang chi tiết thiết bị hiển thị “Chưa có dữ liệu” dù dashboard và SQL có telemetry. Trang quản lý danh sách, dashboard và sensor API hoạt động; device detail placeholder không thuộc acceptance tối thiểu nhưng cần xử lý trước khi demo luồng detail.
- **P2 follow-up:** trang `/commands` ghi trạng thái cho 5 lệnh lịch sử là “Đang gửi...” trong khi DB còn Pending/hết hạn theo bằng chứng migration trước; không được hiểu đây là ACK hay trạng thái bơm thực tế.

## Regression results và QA

- Backend rerun trong acceptance: **192 passed, 16 skipped, 0 failed**. Các 16 skip là SQL fixture tests đang opt-in; kết quả opt-in **16/16 SQL PASS** và full run **208/208 PASS** đã được ghi bằng TRX/report trước đó cho cùng application revision. Không chạy SQL fixtures trong lượt này vì acceptance được giới hạn dùng SmartFarmMiniDb.
- Frontend rerun trong acceptance: **80/80 PASS** (17 test files); `npm run typecheck` PASS; `npm run build` PASS. Build còn cảnh báo chunk `SylvaLivingWorldScene` lớn hơn 500 kB.
- Independent verification của acceptance: đối chiếu health endpoint, Browser MCP route/API observations và SQL snapshot SELECT-only; các giá trị UI/SQL và command counts khớp.
- Không có Agent độc lập khác chạy trong lượt này; QA là đối chiếu chéo bằng các kênh browser, runtime health và SQL độc lập.
- Không lưu screenshot thành file; bằng chứng trình duyệt được lấy từ Browser MCP snapshots/evaluations khi form không chứa credential.
- Git: branch/HEAD như đầu báo cáo; chỉ ba file tài liệu đã có trước lượt này đang modified. Acceptance không sửa application source, không tạo commit, không push/merge.

## Kết luận

| Verdict | Trạng thái |
|---|---|
| AUTH_VERIFIED | **PASS** |
| DEVELOPMENT_ACCEPTANCE | **PASS** |
| CONFIGURATION_SAFETY | **PASS** |
| DEVELOPMENT_FINALIZED | **PASS** — phạm vi telemetry-only |
| READY_FOR_PR | **PASS** — sẵn sàng review; chưa publish |
| ACTUATOR_CONTROL | **NO-GO** |

Giới hạn còn lại: SoilMoisture chưa hiệu chuẩn bằng số đo thực nghiệm; Google OAuth origin chưa được cấu hình; lỗi tải font trong scene iframe; chi tiết thiết bị và nhãn trạng thái lệnh cần hoàn thiện. Không push, tạo PR, merge, tạo command, publish MQTT hay điều khiển phần cứng trong nhiệm vụ này.
