# Smart Farm Mini — Demo Finishing Sprint

**Ngày:** 27/11/2026  
**Branch:** `feature/iot-end-to-end-integration`  
**Phạm vi:** chuẩn bị demo telemetry-only; không lặp lại HIL vật lý đã đạt, không sửa production code.

## Tóm tắt

Telemetry E2E và Dashboard đã có bằng chứng HIL trước đó. Regression hiện tại đạt Backend unit 183/183 test không bị skip, Frontend 28/28, typecheck và build đều PASS. Hai SQL integration suites bị opt-in skip trong lượt Backend mặc định; báo cáo HIL trước ghi nhận 16 SQL tests PASS trên fixture riêng. Không chạy lại SQL integration hoặc thao tác thiết bị trong sprint này.

Dashboard smoke hiện cho thấy thiết bị và sensor readings, API/MQTT/SignalR trạng thái Connected. Tuy nhiên còn nút điều khiển bơm hiện diện trong giao diện telemetry-only, nhãn transport SignalR không chính xác, timestamp dữ liệu cũ chưa rõ trên mobile và WaterLevel đang bị trình bày như phần trăm liên tục. Vì không có quyền sửa production code trong sprint này, các lỗi được ghi thành đề xuất, chưa sửa.

**Kết luận:** **CONDITIONAL GO** cho demo có người giám sát, chỉ xem telemetry, không dùng các nút điều khiển. Chưa đạt trạng thái demo tự phục vụ/chuyên nghiệp cho đến khi khóa đường điều khiển khỏi demo và thống nhất API URL E2E.

## 1. Các vấn đề còn lại

| Ưu tiên | Vấn đề | Bằng chứng / tác động | Đề xuất tối thiểu và regression |
|---|---|---|---|
| **P0** | Dashboard vẫn hiện “Bật tưới nhanh” và đường dẫn điều khiển trong chế độ telemetry-only. | Browser MCP thấy CTA trong Dashboard. Runtime `CommandDispatchEnabled=false` ngăn dispatcher, nhưng `DeviceCommandService` vẫn có thể lưu yêu cầu thành Pending. Không coi việc dispatch tắt là khóa UI/API. | Thêm chế độ demo/control-disabled đồng bộ giữa Dashboard và Backend. Ẩn/vô hiệu hóa CTA; Backend từ chối tạo command khi dispatch bị tắt. Test không có active CTA và API không tạo Pending. Chỉ triển khai sau khi operator phê duyệt sửa production code. |
| **P1** | SignalR báo Connected nhưng dòng transport vẫn “Negotiating…”. | Browser MCP xác nhận hai trạng thái đồng thời. Source dò private fields không được bảo đảm của SignalR client. | Hiển thị trạng thái kết nối mà không khẳng định transport, hoặc chỉ hiển thị transport nếu lấy được qua API công khai. Test Connected + transport Unknown, reconnect và disconnected. |
| **P1** | Reading cuối có thể còn hiển thị khi thiết bị Offline nhưng timestamp không đủ rõ. | Timestamp UI chỉ được đặt khi nhận SignalR event và bị ẩn dưới breakpoint `md`; sau refresh/offline có thể không thấy độ mới của reading. | API summary trả timestamp của reading mới nhất; hiển thị “Cập nhật lần cuối” và dấu stale/offline ở cả mobile. Test refresh, offline và layout nhỏ. |
| **P1** | WaterLevel nhị phân đang được format như giá trị phần trăm liên tục. | Float switch chỉ mã hóa hai trạng thái 0/100. | Hiển thị “Đủ nước/Thiếu nước” hoặc “Có/Không có nước”, có nhãn phao; test cả hai trạng thái và unknown. |
| **P1 — cấu hình demo** | `.env.local` hiện chỉ tới `http://localhost:5205`, trong khi Backend E2E chạy cổng 5206. | Host health tại 5205 không có listener; 5206 trả Ready và đúng Fresh E2E. Frontend smoke qua cấu hình runtime 5206 thành công. QA ghi nhận 5205 bị từ chối khi reload; API/SignalR sau đó tự refresh session rồi hoạt động. | Dùng hướng dẫn khởi động ghi rõ `VITE_API_BASE_URL=http://127.0.0.1:5206` cho cửa sổ Frontend demo và kiểm tra health trước khi mở trang. Chưa đổi `.env.local` của người dùng. |
| **P2** | `--` không phân biệt sensor chưa tích hợp với sensor được hỗ trợ nhưng chưa có mẫu. | SoilMoisture và WaterTemperature không có trong firmware demo; card để `--`. | Hiển thị “Chưa tích hợp” cho hai sensor này và “Chưa nhận dữ liệu” cho sensor hỗ trợ. Test từng trạng thái. |
| **P2** | Loading và lỗi API ban đầu không rõ. | Dashboard không có trạng thái loading/error/retry rõ ràng; lỗi được giữ im lặng. | Thêm skeleton/loading, lỗi có nút thử lại và trạng thái phục hồi. Test pending, lỗi, retry, thành công. |
| **P2** | Google Sign-In localhost trả 403. | Browser console báo origin localhost không được phép cho client ID; email/password login vẫn hoạt động. | Hoặc cho phép origin demo trong OAuth client phù hợp, hoặc ẩn Google button ở local demo. Không thay đổi OAuth config trong sprint này. |
| **P3 / chưa xác minh** | Responsive layout. | Source dùng `sm/md/lg` breakpoints nhưng Browser MCP hiện tại không có lệnh đổi viewport. | QA trực quan 360 px, 768 px và desktop sau khi có công cụ viewport; không có bằng chứng cần sửa layout ngay. |

## 2. Backend, MQTT và Database

Backend Agent đã kiểm tra runtime và code, cùng truy vấn chỉ đọc đúng database `SmartFarmMini_E2E_Fresh_20261126` trên LocalDB:

- `/health/ready`: Ready; database đúng tên Fresh E2E; MQTT Connected/TLS 8883; topic telemetry của `FARM-ESP32-001` được cấp `GrantedQoS1`; `CommandDispatchEnabled=false`; ACK subscription disabled.
- Thiết bị `FARM-ESP32-001` đang active/online, `LastSeenAtUtc` gần thời điểm truy vấn.
- Lệnh operator đã tạo vẫn `START_PUMP / Pending`, đã hết hạn, `DispatchAttemptCount=0`, không có ACK/completion. Không đọc payload, không cập nhật lệnh, không publish.
- `MqttHostedService` chỉ gọi dispatcher khi bật dispatch. `PendingCommandDispatcher` trả về trước khi query/claim khi dispatch tắt. API lưu command vào hàng đợi; MQTT client chặn command-topic publish khi dispatch tắt.
- Không có kết luận về việc command có từng được publish trong lịch sử broker hay bơm vật lý từng chạy hay không. Không có ACK hoặc trạng thái phần cứng chứng minh việc thực thi.
- `MqttMessageHandler` cập nhật heartbeat trước khi validate payload telemetry. Đây là semantics hiện tại; nếu thay đổi, cần regression riêng để không đánh dấu thiết bị online dựa trên payload sai.

Không truy cập `SmartFarmMiniDb` hoặc database E2E cũ. Không chạy migration. Không tạo fixture mới trong sprint này. Browser app tự gọi `POST /api/Auth/refresh-token` sau khi một lần `/api/Auth/me`/SignalR negotiation nhận 401; lần refresh trả 200 và có thể đã xoay vòng refresh-token state của tài khoản test trong Fresh DB. Không đọc token/row.

## 3. Hiệu năng và ổn định

| Ưu tiên | Nhận định | Đề xuất |
|---|---|---|
| P2 | `App.tsx` eager-import mọi page; build hiện tạo bundle JS khoảng **597.71 kB raw / 166.81 kB gzip**, vượt cảnh báo 500 kB của Vite. | Route-level lazy loading cho Sensors, Irrigation, History, Alerts, Commands, Settings; thêm smoke test Suspense fallback và đo chunks sau build. Tránh manual chunk rules trước khi đo. |
| P2 | SignalR context giữ các state `lastTelemetry`, `lastDeviceStatus`, `lastCommandStatus` không có consumer; mỗi lần cập nhật có thể làm status-only consumers rerender do provider value mới. | Bỏ state/API fields không dùng hoặc tách event context khỏi connection-status context; memoize provider value. Thêm render-count test và giữ test handler delivery. |
| P3 | Dashboard tạo timer flash mới cho mỗi telemetry và không hủy timer cũ/unmount. | Dùng ref để thay timer và cleanup trong effect; fake-timer tests cho event chồng nhau và unmount. |
| PASS | Cleanup callback của SignalR event subscriptions hiện có effect cleanup. | Không có đề xuất sửa `HubConnection.off` trong lần review này. |

## 4. Firmware / Sensor mapping / Demo limitations

Firmware review chỉ đọc source/template, không đọc credential từ ignored `config.h`:

| Phần cứng | GPIO/cách đọc | Backend | Tình trạng demo |
|---|---|---|---|
| DHT11 | DATA GPIO4 | AirTemperature °C, AirHumidity % | Có telemetry; chưa đối chiếu thiết bị chuẩn. |
| Phao 2 dây | GPIO27, `INPUT_PULLUP` | WaterLevel mã hóa 0/100 | Hai trạng thái nhị phân; không phải phép đo liên tục. |
| YL-38/YL-69 | AO GPIO34, ADC thô | Không phát SoilMoisture | Chưa hiệu chuẩn theo đất. |
| DS18B20 | Không có trong cấu hình demo | Không phát WaterTemperature | Chưa tích hợp. |
| Relay IN | GPIO26 theo sơ đồ | Không có trạng thái bơm vật lý | Telemetry-only firmware không sử dụng chân này. |

Nguồn chi tiết: [README demo telemetry-only](../docs/telemetry-only-demo.md), [firmware README](../firmware/esp32-controller/README.md), [HIL E2E report](SMARTFARM_HIL_E2E_QA_REPORT.md). Credential ESP32 từng bị lộ vẫn là rủi ro chưa xử lý; không đưa giá trị nào vào tài liệu.

## 5. Tài liệu và walkthrough

Documentation Agent chỉ sửa tài liệu, không sửa source/firmware:

- [README.md](../README.md) liên kết tới hướng dẫn demo và mô tả bản telemetry-only.
- [firmware/esp32-controller/README.md](../firmware/esp32-controller/README.md) đã sửa mô tả cũ về command/ACK để khớp `TelemetryOnly=true`.
- [docs/telemetry-only-demo.md](../docs/telemetry-only-demo.md) có setup, Mermaid flow một chiều, bảng GPIO/sensor, giới hạn, HIL evidence và walkthrough 5 phút.
- Tài liệu cảnh báo không bấm pump controls, không flash trong walkthrough, giữ dispatch false và không suy luận trạng thái bơm vật lý.

## 6. Regression verification và QA độc lập

| Kiểm thử | Kết quả sprint này | Bằng chứng |
|---|---|---|
| Backend unit suite | **PASS:** 183 passed, 0 failed, 16 skipped / 199 total | `.ai/test-results/demo-finishing/demo-finishing-backend.trx`. 16 skip là SQL opt-in suites; không mở fixture/database trong lượt này. |
| Frontend | **PASS:** 28/28, 8 test files | `npm run test`. |
| Typecheck | **PASS** | `npm run typecheck`. |
| Production build | **PASS**; có warning chunk >500 kB | `npm run build`. |
| Browser MCP | Dashboard render/smoke **PASS một lần**; sau reload có 401 rồi tự refresh 200, SignalR/API thành công. QA khác ghi nhận một lần endpoint mặc định 5205 connection refused. | Screenshot: `.ai/test-results/demo-finishing/dashboard-smoke.jpg`. Do phiên E2E cần refresh session, không coi browser smoke là hoàn toàn read-only. |
| SQL integration | Không chạy lại trong sprint này | Baseline HIL report trước đó ghi nhận 16/16 PASS trên fixture riêng; không tạo DB mới trong sprint này. |
| Physical HIL | Không lặp lại | Dùng kết quả HIL đã hoàn thành; không flash hoặc thao tác phần cứng. |

Independent QA xác nhận Backend/Frontend test outcomes và kiểm tra Browser MCP. QA không click command control, không publish, không flash, không truy vấn database. Backend Agent riêng đã xác minh `/health/ready` và command state trong đúng Fresh E2E bằng truy vấn đọc.

## 7. Sẵn sàng demo và yêu cầu duyệt tiếp

**Telemetry-only demo: CONDITIONAL GO**, chỉ khi:

1. Frontend chạy với API URL 5206 đúng Backend E2E và `/health/ready` trả đúng Fresh database.
2. Người trình bày không bấm `Bật tưới nhanh`, `Bật/Tắt bơm` hoặc command controls.
3. Backend tiếp tục `CommandDispatchEnabled=false`; không bật command subscription/ACK.
4. Demo nói rõ float switch là nhị phân, soil/water temperature chưa tích hợp, DHT11 chưa hiệu chuẩn và trạng thái bơm chưa được xác minh.
5. Credential exposure được giữ là unresolved risk; không tuyên bố đã xoay vòng/an toàn.

**Pump/relay control: NO-GO.** Lệnh chờ operator tạo chưa có ACK/execution proof và demo không được dùng để điều khiển phần cứng.

Không có production code hoặc firmware nào được chỉnh trong sprint này. Các sửa P0/P1 ở bảng đề xuất cần operator phê duyệt trước khi triển khai. Không commit, push hoặc merge. Working-tree changes có trước sprint được giữ nguyên.
