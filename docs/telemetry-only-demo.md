# Smart Farm Mini — hướng dẫn demo telemetry-only

Tài liệu này mô tả bản demo đang dùng để xem telemetry từ ESP32 trên Dashboard. Phạm vi demo là giám sát một chiều; không điều khiển relay hoặc bơm.

## Luồng dữ liệu

```mermaid
flowchart LR
    DHT[DHT11<br/>GPIO4] --> ESP[ESP32 telemetry-only]
    Float[Phao<br/>GPIO27] --> ESP
    YL[YL-38 AO / YL-69<br/>GPIO34, ADC thô] -. Chưa phát SoilMoisture .-> ESP
    ESP -->|MQTT TLS, telemetry QoS 1| Broker[EMQX]
    Broker -->|Subscribe telemetry topic| API[ASP.NET Core WebAPI]
    API -->|Validate và lưu| DB[(SQL Server E2E)]
    API -->|REST + SignalR| Web[React Dashboard]
```

Không có luồng command trong sơ đồ demo. Firmware ở `TelemetryOnly=true` chỉ publish telemetry; nó không subscribe command, không publish ACK và không dùng relay/bơm.

## Bảng ánh xạ sensor

| Phần cứng | Pin/cách đọc | Kiểu dữ liệu Backend | Trạng thái demo |
|---|---|---|---|
| DHT11 | DATA GPIO4 | `AirTemperature` °C, `AirHumidity` % | Được publish; chưa đối chiếu bằng thiết bị hiệu chuẩn độc lập. |
| Công tắc phao 2 dây | GPIO27 + GND, `INPUT_PULLUP` | `WaterLevel` 0% hoặc 100% | Trạng thái nhị phân; 0/100 mã hóa phao báo có/không có nước, không phải phần trăm liên tục. |
| YL-38 + YL-69 | AO GPIO34 | Chưa có `SoilMoisture` | Chỉ đọc ADC thô để chẩn đoán; chưa hiệu chuẩn trong đất và không gửi phần trăm. |
| DS18B20 | Chưa có trong cấu hình demo | Chưa có `WaterTemperature` | Không được đo. |
| Relay IN | GPIO26 theo sơ đồ đấu nối | Không có trạng thái bơm vật lý | Telemetry-only firmware không kích hoạt chân này. |

Phao có thể tạo mẫu chuyển tiếp khi đang dịch chuyển; đánh giá trạng thái sau khi phao đứng yên. Nếu thiết bị Offline, số đo trên Dashboard là reading cuối đã lưu; hãy xem timestamp để biết độ mới.

## Khởi động môi trường E2E

### Backend

Khởi chạy Backend bằng cấu hình E2E đã được xác minh, không dùng cấu hình Development mặc định nếu nó trỏ tới database khác. Trước khi mở Dashboard, kiểm tra `GET /health/ready` phải xác nhận:

- `databaseName=SmartFarmMini_E2E_Fresh_20261126` và database Ready.
- MQTT Connected qua TLS; subscription được cấp cho đúng telemetry topic của thiết bị.
- `commandCreationEnabled=false`, `commandDispatchEnabled=false` và acknowledgement subscription disabled.
- Thiết bị demo đã đăng ký/active.

Lưu connection string, JWT key và MQTT password trong User Secrets hoặc secret store ngoài repository. Không chạy migration, không đưa secret vào `.env`, README, log hoặc lệnh có thể lưu vào shell history.

### Frontend

Đảm bảo Backend E2E đã chạy. Từ thư mục repository, dùng launcher có preflight:

```powershell
& .\.ai\Start_Fresh_E2E_Frontend.ps1
```

Launcher gọi `/health/ready` trước khi mở Vite; nó dừng nếu DB không đúng `SmartFarmMini_E2E_Fresh_20261126`, telemetry cho `FARM-ESP32-001` không Ready/Connected trên topic chính xác, command creation/dispatch không tắt, ACK subscription bật, hoặc cổng 5173 đã bị chiếm. API URL 5206, E2E mode và controls-disabled chỉ được đặt trong process Vite; file `.env.local` không bị thay đổi. E2E mode yêu cầu API URL tường minh và không rơi về 5205. Không khởi động Vite thủ công cho phiên demo này.

Mở `http://127.0.0.1:5173/dashboard` và đăng nhập bằng tài khoản E2E đã được cấp riêng. Không ghi password/token vào ảnh chụp hoặc tài liệu.

### Firmware

Project telemetry dùng `firmware/esp32-controller/telemetry/`. File `config.example.h` là mẫu; `config.h` local phải được Git bỏ qua. Xác nhận local config dùng DeviceCode đã đăng ký, TLS/CA đúng broker và `TelemetryOnly=true`. Không chép nội dung config hoặc secret vào báo cáo. Việc build/flash không nằm trong walkthrough này.

## Walkthrough thuyết trình (khoảng 5 phút)

1. Mở Dashboard, chỉ trạng thái API, MQTT và SignalR.
2. Chọn `FARM-ESP32-001`; giải thích DHT11 cung cấp nhiệt độ/độ ẩm không khí và phao biểu diễn trạng thái 0/100.
3. Chờ Dashboard nhận mẫu mới mà không reload; sau đó reload một lần để minh họa dữ liệu persisted.
4. Mở danh sách thiết bị, giải thích Online/Offline và Last Seen. Khi Offline, phân biệt rõ số đo cuối với dữ liệu mới.
5. Kết thúc bằng giới hạn: không có soil moisture đã hiệu chuẩn, không có water temperature, không xác nhận trạng thái bơm vật lý và không điều khiển actuator.

Chế độ demo ẩn các nút điều khiển và Backend Development từ chối command mới trước khi lưu. Vẫn không dùng lệnh điều khiển trong walkthrough telemetry-only; không dùng môi trường cấu hình khác hoặc bật lại command creation/dispatch.

## Bằng chứng HIL và regression đã ghi nhận

Báo cáo HIL ngày 27/11/2026 ghi nhận telemetry từ ESP32 qua MQTT → Backend → SQL → Dashboard, cập nhật realtime và persistence sau refresh; trạng thái thiết bị chuyển Offline khi mất nguồn và phục hồi sau khi ESP32/MQTT kết nối lại. Phase phao PASS có điều kiện: một mẫu 0% xuất hiện trong lúc operator di chuyển phao, sau đó trạng thái ổn định ở 100%.

Regression được ghi nhận: Backend 183 unit tests PASS; 16 SQL integration tests PASS trên fixture kiểm thử riêng; Frontend 28 tests PASS; typecheck/build PASS. Kiểm thử SQL và Browser phải được xem cùng điều kiện chạy/giới hạn trong [báo cáo HIL](../.ai/SMARTFARM_HIL_E2E_QA_REPORT.md); không suy diễn các kết quả này thành kiểm thử lại phần cứng trong mỗi lần demo.

## Giới hạn và cảnh báo

- Bản demo là telemetry-only; không suy luận trạng thái thực tế của bơm từ trạng thái Backend.
- `WaterLevel` là trạng thái phao nhị phân, không phải phép đo analog liên tục.
- YL-69 chưa hiệu chuẩn theo đất, nên không hiển thị phần trăm `SoilMoisture`.
- DHT11 chưa được đối chiếu với thiết bị tham chiếu; số đo không phải chứng nhận độ chính xác.
- Google Sign-In trên localhost có thể báo origin chưa được cấp phép; tài khoản E2E local là đường đăng nhập dùng trong demo.
- Báo cáo HIL ghi nhận credential MQTT ESP32 từng bị lộ và chưa xác minh xoay vòng. Không tuyên bố credential đã an toàn.
- Chỉ dùng database E2E được chỉ định; giữ `CommandDispatchEnabled=false`; không gửi MQTT command, không kích hoạt pump/relay và không flash trong walkthrough.
