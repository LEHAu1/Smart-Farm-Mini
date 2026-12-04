# Smart Farm Mini — hướng dẫn demo telemetry-only

Demo hiện nhận dữ liệu một chiều từ ESP32, lưu readings và hiển thị chúng trên Dashboard. Pump/relay control và automatic irrigation chưa sẵn sàng. Firmware `TelemetryOnly=true`; Backend giữ `CommandQueue:CommandCreationEnabled=false` và `Mqtt:CommandDispatchEnabled=false`.

## Luồng dữ liệu

```mermaid
flowchart LR
    DHT[DHT11 GPIO4] --> ESP[ESP32 telemetry-only]
    Float[Phao GPIO27] --> ESP
    Soil[YL-69 ADC GPIO34] -. Chỉ raw / chưa hiệu chuẩn .-> ESP
    ESP -->|MQTT TLS, QoS 1| Broker[EMQX]
    Broker -->|Telemetry subscribe| API[ASP.NET Core WebAPI]
    API -->|Validate và persist| DB[(SQL Server)]
    API -->|REST + SignalR| Web[React Dashboard]
```

Không có command/ACK hoặc actuator trong demo telemetry-only.

## Chọn môi trường

### Development thông thường

- Backend: `http://127.0.0.1:5205`, profile `Development`.
- Frontend: `http://127.0.0.1:5173`.
- Database theo `ConnectionStrings:DefaultConnection`; hiện cấu hình Development trỏ `SmartFarmMiniDb` trên LocalDB.
- MQTT dùng EMQX Cloud TLS/8883, backend principal riêng, chỉ subscribe `smartfarm/device/FARM-ESP32-001/telemetry`.
- Telemetry mới sẽ ghi vào database hiệu lực. Trước khi chạy, xác minh `/health/ready` có đúng `databaseName`, MQTT Connected, đúng topic/GrantedQoS và command creation/dispatch false. Không chạy migration khi khởi động demo.

Từ root repo:

```powershell
dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http
```

Terminal thứ hai:

```powershell
cd frontend/smartfarm-web
npm ci
npm run dev -- --strictPort
```

Mở `http://127.0.0.1:5173/dashboard`. `.env.local` phải trỏ API tới `http://localhost:5205`; không commit file này. MQTT password đặt trong .NET User Secrets, không đưa vào appsettings, README hoặc log.

### Fresh E2E riêng biệt

E2E là môi trường độc lập; Backend 5206, database disposable `SmartFarmMini_E2E_Fresh_20261126`, Vite launcher có preflight và process env E2E. Chỉ dùng `.ai/Start_Fresh_E2E_Backend.ps1` và `.ai/Start_Fresh_E2E_Frontend.ps1` khi thật sự chạy Fresh E2E. Không dùng launcher này cho Development và không đổi Development sang database E2E.

## Bảng sensor

| Phần cứng | Pin / cách đọc | Contract | Trạng thái |
|---|---|---|---|
| DHT11 | DATA GPIO4 | `AirTemperature` °C, `AirHumidity` % | Telemetry đã nhận; chưa đối chiếu với thiết bị tham chiếu độc lập. |
| Công tắc phao | GPIO27 + GND, `INPUT_PULLUP` | `WaterLevel` 0% / 100% | Trạng thái nhị phân, không phải phần trăm liên tục. |
| YL-38 / YL-69 | AO GPIO34 | `SoilMoisture` % | Software calibration hỗ trợ, nhưng chưa có số đo calibration trong đất; không hiển thị phần trăm chưa hiệu chuẩn. |
| DS18B20 | Chưa tích hợp | `WaterTemperature` | Chưa có dữ liệu. |
| Relay IN | GPIO26 | Pump state | Telemetry firmware không kích hoạt relay; không xác nhận trạng thái bơm vật lý. |

Khi ESP32 Offline, Dashboard có thể giữ reading cuối; đọc trạng thái/timestamp trước khi diễn giải. Phao có thể tạo mẫu chuyển tiếp khi operator di chuyển; đợi trạng thái ổn định.

## Walkthrough

1. Mở Dashboard, kiểm tra Backend/MQTT/SignalR Connected và timestamp.
2. Mở chi tiết `FARM-ESP32-001`; trang tải latest readings theo đúng device ID, hiển thị nhiệt độ/độ ẩm, trạng thái phao, timestamp và trạng thái online/offline. Nếu thiết bị offline, giá trị còn lại là dữ liệu đã lưu gần nhất và có thể đã cũ.
3. Chờ mẫu mới để minh họa realtime, rồi F5 để minh họa persistence.
4. Chỉ trình bày SoilMoisture là chưa hiệu chuẩn; không suy luận bơm đã hoạt động từ Backend.
5. Nêu giới hạn: không có water temperature, chưa hiệu chuẩn soil sensor, không điều khiển pump/relay và không có automatic irrigation.

Trang lịch sử lệnh phân biệt lệnh `Pending` còn hạn là “Chờ xử lý” với lệnh quá `ExpiresAtUtc` là “Đã hết hạn”. ACK chỉ xác nhận thiết bị đã nhận lệnh; nó không chứng minh relay hoặc bơm đã chạy. Demo telemetry-only không tạo/dispatch lệnh.

## Bằng chứng / giới hạn hiện tại

Development runtime ngày 02/12/2026 đã được restart và xác minh lại: health Ready, MQTT reconnect + GrantedQoS1, telemetry mới ghi vào SmartFarmMiniDb, Dashboard/SignalR Connected và F5 giữ readings. Browser xác nhận trang đăng nhập render; fresh login chưa xác minh thành công do lần submit trả 401 bằng thông tin autofill hiện có. Backend 188 passed/16 skipped; Frontend 80 passed; typecheck/build PASS. 16 SQL lease tests là opt-in và không chạy trong suite đó.

ESP32 credential cũ từng được operator báo đã rotate/revoke; chưa kiểm tra ACL độc lập trong phiên này. Một credential autofill test đã xuất hiện trong tool output khi chẩn đoán login; không ghi lại giá trị, hãy rotate nếu còn sử dụng. Không chia sẻ credentials trong ảnh/log.

## Giới hạn an toàn

- Không gửi MQTT command, không kích hoạt relay/bơm, không flash firmware trong walkthrough.
- Không chạy migration, reset hoặc sửa dữ liệu thủ công.
- Chỉ chạy môi trường E2E riêng theo launcher; không trộn DB/cổng với Development.
- `WaterLevel` là binary; SoilMoisture chỉ được hiển thị calibrated khi có điểm ADC đo thực nghiệm.
