# Smart Farm Mini — Fresh E2E Runtime Recovery

**Ngày:** 27/11/2026  
**Nhánh:** `feature/iot-end-to-end-integration`

## Tóm tắt

Đã tạo launcher riêng cho Fresh E2E và hoàn tất rà soát tĩnh. Không khởi động Backend/Frontend, không gọi `/health/ready`, không truy vấn database và không kết nối MQTT trong lượt này. Cổng 5206 đang bị một tiến trình Web API có sẵn chiếm; database hiệu lực của tiến trình đó chưa được xác định an toàn nên runtime bị dừng theo nguyên tắc fail-closed.

## Launcher Backend

Đường dẫn: `.ai/Start_Fresh_E2E_Backend.ps1`.

- Ghim duy nhất database `SmartFarmMini_E2E_Fresh_20261126`; chuỗi kết nối được đặt tường minh, không lấy cấu hình DB mặc định và không có fallback.
- Chạy kiểm tra SQL chỉ đọc với tên database mong đợi và xác nhận chính xác một thiết bị đang hoạt động `FARM-ESP32-001` trước khi có thể bật MQTT.
- Giai đoạn bootstrap đặt MQTT disabled; chỉ sau khi `/health/ready` xác nhận đúng Fresh DB, thiết bị và hai cờ command false mới khởi động tiến trình telemetry.
- Ép `Mqtt__CommandCreationEnabled=false` và `Mqtt__CommandDispatchEnabled=false`; TLS bật trên cổng 8883, principal backend tách biệt, telemetry filter ghim vào topic của `FARM-ESP32-001`, ACK subscription tắt.
- Đọc `Mqtt:BackendE2E:Password` và JWT signing secret từ User Secrets trong bộ nhớ; không in secret, token, header hay chuỗi kết nối.
- Không gọi migration hoặc lệnh cập nhật schema. Chỉ build API vào thư mục artifact riêng.
- Mặc định không khởi động dịch vụ. Cần `-OperatorApproved` để đi vào nhánh startup; launcher từ chối nếu cổng 5206 đã được sử dụng và không dừng tiến trình bên ngoài.
- Đã sửa tìm DLL sau build để tìm duy nhất `SmartFarm.WebAPI.dll` trong cây artifact bao gồm thư mục Target Framework; nếu không tìm thấy đúng một DLL, launcher dừng.

## Rà soát bảo mật và cấu hình

| Hạng mục | Kết quả | Bằng chứng |
|---|---|---|
| PowerShell syntax | PASS | Parser của PowerShell không báo lỗi sau chỉnh sửa. |
| Fresh DB pin / không fallback | PASS (source review) | Hằng số DB duy nhất là Fresh E2E; script không chứa tên DB cũ hoặc `SmartFarmMiniDb`. |
| Approval gate | PASS | Không có `-OperatorApproved` thì launcher dừng ở chế độ preflight. |
| Command creation/dispatch | PASS (source review) | Cả hai biến môi trường được gán chuỗi `false`, bootstrap và operational health đều kiểm tra lại. |
| TLS / broker / topic | PASS (source review) | TLS bật, cổng 8883, broker và telemetry topic được ghim; ACK subscription tắt. |
| Firmware local config | PASS (nonsecret checks) | `config.h` bị Git ignore; TelemetryOnly, TLS, DeviceCode, host và port khớp cấu hình kỳ vọng. Nội dung file và credential không được xuất ra. |
| Migration / ghi DB | PASS (source review) | Không có lệnh migration; preflight SQL chỉ SELECT và guard danh tính. |
| DLL artifact discovery | PASS (source review) | Tìm assembly duy nhất trong `bin\SmartFarm.WebAPI\Debug\...`; sai số lượng thì dừng. Chưa chạy build trong lượt này. |
| CA phía Backend | NOT VERIFIED | Script xác nhận TLS/host/port, nhưng chưa xác minh CA store hoặc chứng thư broker bằng kết nối thực. |

Một reviewer độc lập đã đọc tĩnh hai launcher. Reviewer xác nhận không thấy ghi SQL, command publish, migration hoặc việc dừng/khởi động lại tiến trình không thuộc launcher; runtime và CA vẫn chưa được xác minh.

## Backend runtime và port 5206

- Đọc metadata Windows host cho thấy PID `22296` là `dotnet.exe`, chạy `SmartFarm.WebAPI.dll` từ repo hiện tại, với URL `http://127.0.0.1:5206`.
- Không thể xác định database mà tiến trình đang dùng từ metadata an toàn đã thu thập. Vì vậy **không gọi** `/health/ready`, không đọc environment của tiến trình, không dừng tiến trình và không khởi chạy tiến trình thay thế.
- Thử preflight launcher không khởi động dịch vụ và dừng với thông báo cổng đang được tiến trình `dotnet` PID 22296 sử dụng.

**Backend startup:** BLOCKED.  
**Fresh DB health identity:** NOT VERIFIED.  
**MQTT CONNACK/SUBACK:** NOT RUN.  
**Telemetry ingestion/persistence:** NOT RUN.

## Frontend và Browser E2E

- `.ai/Start_Fresh_E2E_Frontend.ps1` được rà soát tĩnh: ghim API vào `http://127.0.0.1:5206`, yêu cầu health đúng Fresh DB và command flags false, đặt `VITE_E2E_MODE=true`, `VITE_CONTROL_DISABLED=true`, từ chối cổng 5173 đang bận và không sửa `.env.local`.
- Frontend không được khởi chạy vì Backend preflight chưa PASS và chưa có phê duyệt vận hành.
- Browser MCP E2E không chạy; chưa có bằng chứng runtime về login/session, thiết bị, SignalR, dashboard, timestamps, WaterLevel, unsupported sensors hoặc việc tải lại dữ liệu.

**Frontend startup:** NOT RUN.  
**Browser E2E:** NOT RUN.

## Command safety và regression

- Cấu hình launcher ép `commandCreationEnabled=false` và `commandDispatchEnabled=false`; tuy nhiên cờ hiệu lực runtime chưa xác minh vì không gọi health trên tiến trình đang chiếm cổng.
- Không truy vấn hoặc sửa DeviceCommands; không publish MQTT; không có thao tác bơm/relay.
- Baseline trước đó được cung cấp là Backend 187 tests và Frontend 41 tests, cùng typecheck/build PASS. Các bộ test này không được chạy lại trong lượt recovery này.

## Kết luận

**Launcher source review:** PASS có điều kiện.  
**Runtime demo readiness:** BLOCKED / chưa đủ bằng chứng để kết luận GO.

Điều kiện tiếp theo: operator cần xác định tiến trình PID 22296 và giải phóng cổng 5206 theo quy trình của mình. Sau đó cần phê duyệt rõ việc khởi động Backend Fresh E2E. Chỉ khi `/health/ready` xác nhận Fresh database, MQTT telemetry readiness và cả hai command flags false mới được phép tiến tới phê duyệt riêng cho Frontend và Browser E2E.
