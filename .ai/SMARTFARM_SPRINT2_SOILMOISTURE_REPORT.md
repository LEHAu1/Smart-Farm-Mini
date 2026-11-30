# Smart Farm Mini — Sprint 2 Soil Moisture Report

**Ngày:** 30/11/2026  
**Nhánh:** `feature/iot-end-to-end-integration`

## Kiến trúc và hợp đồng hiện có

- Backend đã có `SensorType.SoilMoisture = 1`, DTO, kiểm tra miền 0–100, ghi SensorReading, latest/history API và SignalR. Payload hiện dùng `{ messageId, sensorType, value, unit, recordedAtUtc? }`.
- Vì luồng dữ liệu đã được hỗ trợ, Sprint này không sửa Backend và không cần migration.
- Firmware đọc ADC 12-bit tại GPIO34. Trước thay đổi, firmware lấy trung bình 8 mẫu nhưng chỉ log ADC thô, không gửi `SoilMoisture`.
- Dashboard đã có card, latest telemetry và history; trước thay đổi card luôn hiện “Chưa tích hợp”.

## Thay đổi

### Firmware

- Thêm `soil_moisture_calibration.h`: kiểm tra endpoints khác nhau và trong miền ADC 0–4095; đổi phần trăm theo cả hai chiều ADC; kẹp kết quả 0–100; lấy trung bình các mẫu và từ chối mẫu ngoài miền.
- Firmware chỉ enqueue `SoilMoisture` khi hiệu chuẩn hợp lệ. Mặc định hai calibration macros là sentinel `0xFFFF`, bằng nhau và không hợp lệ, vì vậy firmware hiện chỉ log ADC chẩn đoán và không phát phần trăm giả.
- DHT11, WaterLevel, `TelemetryOnly=true`, không subscribe command, không ACK và không có đường điều khiển relay/bơm được giữ nguyên.
- Không đọc hoặc sửa `include/config.h` bị ignore; không flash thiết bị.

### Backend

- Không có thay đổi; contract và persistence đã tồn tại.

### Frontend

- Card SoilMoisture đọc giá trị latest telemetry, không dùng trung bình summary thay thế khi thiếu latest.
- `VITE_SOIL_MOISTURE_CALIBRATED=false` hoặc chưa đặt sẽ hiện “Chưa hiệu chuẩn”. Sau khi hiệu chuẩn vật lý được xác nhận và cấu hình được bật, card hiển thị giá trị phần trăm; nếu chưa nhận dữ liệu sẽ hiện “Chưa có dữ liệu”.
- Giữ nguyên hành vi timestamp/offline và controls-disabled. Thêm test cho trạng thái chưa hiệu chuẩn, calibrated-no-data và SignalR realtime.

## Kết quả kiểm thử

| Kiểm thử | Kết quả |
|---|---|
| Backend unit tests | PASS — 187 passed, 16 skipped, 0 failed (203 total). SQL integration cases nằm trong nhóm skipped; không truy cập DB. |
| Frontend tests | PASS — 44 tests, 13 test files. |
| Frontend typecheck | PASS. |
| Frontend production build | PASS; Vite báo chunk JavaScript lớn hơn 500 kB (cảnh báo hiện có). |
| PlatformIO `run -e esp32dev` | PASS — build-only, firmware tạo thành công; không upload/flash. RAM 14.4%, Flash 69.7%. |
| Soil C++ host unit tests | NOT RUN — test source đã thêm, nhưng host C++ compiler không có trong PATH. |
| SQL fixture tests | NOT RUN — cần database fixture disposable được phê duyệt; không dùng DB thật. |
| Browser smoke | NOT RUN trong Sprint này. |

## Independent QA

Reviewer độc lập xác nhận phép tính hỗ trợ cả hai cực tính ADC, từ chối endpoints không hợp lệ và giữ giới hạn 0–100; sentinel mặc định không phát SoilMoisture. Reviewer cũng chạy lại Frontend suite độc lập: 44/44 PASS. QA không truy cập database, MQTT, firmware vật lý hoặc local `config.h`. Calibration vật lý, host C++ test execution và flash vẫn chưa được xác minh.

## Calibration evidence và giới hạn

- Chưa có ADC samples thực tế từ đầu dò trong đất khô và đất ẩm có kiểm soát. Không đặt endpoints giả định và không bật frontend calibration flag.
- Vì vậy chưa có calibrated `SoilMoisture` telemetry để đối chiếu Serial → MQTT → Backend → SQL → Dashboard.
- Firmware binary đã build nhưng chưa flash. Firmware đang chạy trên thiết bị chưa được xác minh có chứa thay đổi này.

## HIL steps cần hoàn tất

1. Thu thập nhiều mẫu ổn định của đầu dò trong mẫu đất khô đại diện; ghi lại các giá trị ADC thực tế.
2. Thu thập nhiều mẫu ổn định của cùng đầu dò trong mẫu đất ẩm có kiểm soát; không nhúng probe trực tiếp vào nước.
3. Đối chiếu trung bình, cực tính và nhiễu; operator duyệt endpoints trước khi đặt chúng vào local config.
4. Build lại; yêu cầu phê duyệt riêng trước khi flash.
5. Theo dõi telemetry thực, lưu DB và Dashboard; chỉ bật `VITE_SOIL_MOISTURE_CALIBRATED=true` sau khi calibration đã được áp dụng và xác minh.

## An toàn và kết luận

- Không truy cập SmartFarmMiniDb, E2E database cũ hay Fresh E2E database; không chạy migration, không publish MQTT command và không điều khiển phần cứng.
- **GO:** phần mềm xử lý calibration với sentinel fail-closed; các regression tests đã chạy đều đạt; ESP32 firmware build-only thành công.
- **NO-GO:** demo SoilMoisture đã hiệu chuẩn trên phần cứng cho đến khi thu thập và duyệt số đo thật, flash được phê duyệt riêng và có bằng chứng E2E thực tế.
