# Smart Farm Mini — Demo P0/P1 Remediation Report

**Ngày:** 27/11/2026  
**Branch:** `feature/iot-end-to-end-integration`  
**Phạm vi:** telemetry-only demo; không truy cập database, broker hoặc phần cứng trong lần remediation.

## Kết luận

**Source và automated regression: PASS. Runtime Browser E2E: BLOCKED.**

Các lỗi an toàn/cách hiển thị P0/P1 đã được xử lý trong source. Chế độ điều khiển UI bị khóa fail-closed; Backend Development từ chối lệnh mới trước khi ghi; preflight Dashboard xác nhận đúng Fresh E2E API và cấu hình telemetry. Không có bằng chứng runtime trong phiên này vì Backend/Frontend không chạy và Chrome bridge không khả dụng.

**Demo telemetry-only: CONDITIONAL GO** sau khi operator khởi động đúng Backend E2E và dùng launcher Frontend; phải xác nhận trang health đúng database trước khi trình bày.  
**Pump/relay control: NO-GO.** Không flash, không publish command và không bật actuator.

## 1. Nguyên nhân và thay đổi

### P0 — chặn command ở Backend và Frontend

- Thêm `Mqtt:CommandCreationEnabled`, tách riêng với `CommandDispatchEnabled`. `appsettings.Development.json` đặt cả hai là `false` cho demo.
- `DeviceCommandService.CreateCommandAsync` ném `DeviceCommandCreationDisabledException` trước khi truy vấn thiết bị hoặc gọi repository. Historical Pending commands không được đọc, sửa hay xóa.
- Exception middleware trả HTTP **409 Conflict** với mã `DEVICE_COMMANDS_DISABLED`.
- `/health/ready` hiện công bố hai boolean hiệu lực `commandCreationEnabled` và `commandDispatchEnabled`, không tiết lộ secret.
- Frontend dùng `VITE_CONTROL_DISABLED`; khi unset hoặc `true`, mọi control bị ẩn và handler cũng từ chối chạy. Chỉ `false` tường minh mới mở controls.
- Dashboard ẩn “Bật tưới nhanh”, đổi link khu tưới thành “Chi tiết tưới”; PumpControl, Irrigation (bơm, emergency stop, sửa/tạo rule) và Commands (modal tạo lệnh) đều bị khóa. Sensor, device, history và trạng thái vẫn xem được.

### P1 — Dashboard và SignalR

- Bỏ suy đoán transport từ private fields của SignalR. Khi Connected, UI hiển thị “Không công khai” nếu thư viện không cung cấp transport qua public API; không còn trạng thái Connected kèm “Negotiating…”.
- Sau refresh, Dashboard truy vấn latest-reading API và hiển thị `lastUpdatedAtUtc`. Cảnh báo offline liệt kê từng thiết bị bằng tên + DeviceCode và `LastSeenAtUtc`; trạng thái cảnh báo được cập nhật lại khi có device-status event.
- WaterLevel hiển thị trạng thái nhị phân `Thiếu nước` / `Đủ nước`; giá trị khác/thiếu dữ liệu được ghi riêng thay vì thể hiện phần trăm liên tục.
- SoilMoisture chưa hiệu chuẩn và WaterTemperature chưa tích hợp hiển thị `Chưa tích hợp`; sensor được hỗ trợ nhưng chưa có mẫu hiển thị `Chưa có dữ liệu`.

### Fresh E2E API URL và preflight

- API REST và SignalR dùng chung resolver `API_BASE_URL`.
- Trong `VITE_E2E_MODE=true`, thiếu `VITE_API_BASE_URL` sẽ báo lỗi thay vì fallback về cổng 5205. Ngoài E2E, fallback Development hiện có vẫn được giữ.
- Thêm `.ai/Start_Fresh_E2E_Frontend.ps1`. Script chỉ mở Vite sau khi `/health/ready` xác nhận database chính xác `SmartFarmMini_E2E_Fresh_20261126`, telemetry Ready/Connected, thiết bị `FARM-ESP32-001` active, topic telemetry chính xác, ACK subscription disabled, command creation/dispatch disabled và cổng 5173 đang trống.
- Launcher đặt URL 5206, E2E mode và control-disabled trong process Vite; không sửa `.env.local`. Nếu preflight không đạt hoặc cổng bị chiếm, script dừng trước khi mở Vite.

## 2. Trước và sau

| Hành vi | Trước | Sau |
|---|---|---|
| Gửi command khi dispatcher tắt | API có thể lưu command Pending | Backend trả 409 trước truy vấn/ghi; UI không đưa ra control trong demo |
| Dashboard quick action | Có link “Bật tưới nhanh” | Ẩn trong chế độ telemetry-only |
| Trang Irrigation/Commands | Có thể hiện control/modal | Chỉ xem trạng thái/lịch sử; handler và modal đều bị khóa |
| SignalR Connected | Có thể vẫn ghi “Negotiating…” | Connected + transport không công khai, không suy đoán private state |
| Sau refresh/offline | Timestamp toàn cục có thể vắng, thiết bị stale khó nhận diện | Khôi phục thời điểm reading; cảnh báo từng thiết bị kèm DeviceCode và last seen |
| Float switch | Có thể bị trình bày như % | Hai trạng thái có nhãn; unknown/invalid tách biệt |
| Fresh E2E URL | Có fallback 5205 nếu thiếu env | E2E yêu cầu URL tường minh; launcher pin 5206 và kiểm tra health trước |

## 3. Regression và QA

| Kiểm tra | Kết quả | Bằng chứng / giới hạn |
|---|---|---|
| Backend unit + controller/service/middleware | **PASS:** 187 passed, 0 failed, 16 skipped / 203 total | Independent QA chạy với artifacts riêng; TRX: `.ai/test-results/qa-remediation-trx/qa-remediation-backend.trx`. Kiểm tra rejection, không gọi Add/Save, HTTP 409/code và readiness flags. |
| SQL integration | **BLOCKED / NOT RUN** | 16 opt-in SQL tests được skip. Harness có thể tạo database SQL riêng và chạy migration; không thực hiện do phạm vi chỉ cho phép Fresh E2E và không có fixture riêng được phê duyệt. Không truy cập Fresh DB trong lượt này. |
| Frontend tests | **PASS:** 41/41 trên 13 files | Independent QA rerun; gồm controls, timestamp/offline, WaterLevel, API resolver. |
| Typecheck | **PASS** | Independent QA rerun và build chạy lại typecheck. |
| Production build | **PASS** | Build thành công; bundle JS khoảng **600.81 kB raw / 167.94 kB gzip**, Vite vẫn cảnh báo chunk vượt 500 kB. |
| E2E launcher | **PASS — syntax/fail-closed** | PowerShell parser không có lỗi. Chạy thử khi backend không tồn tại dừng trước khi Vite khởi động; không có DB/API write. |
| Browser MCP | **BLOCKED** | Chrome bridge báo privileged native pipe unavailable / browser-client not trusted; không dùng connector khác để vượt trust boundary. QA xác nhận cổng 5206 và 5173 không listen, nên không khởi động dịch vụ hoặc giả lập Browser PASS. |
| Secret scan | **PASS trong phạm vi artifact mới** | QA quét không in giá trị các pattern JWT/MQTT trong launcher, API resolver/tests và TRX; không có match. |
| MQTT/Database/Hardware | **NOT RUN** | Không kết nối broker, không truy vấn DB, không publish, không flash, không thao tác relay/bơm. |

Backend test đầu tiên dùng output mặc định bị khóa bởi WebAPI process đang giữ DLL; đã dừng test đó và chạy lại thành công với artifacts riêng, không thay thế hay dừng process đó. Lượt QA cuối cùng xác nhận bộ test độc lập ở artifacts riêng.

## 4. Files được sửa trong sprint

**Backend:**

- `backend/SmartFarm.Application/Common/Configurations/DeviceCommandQueueOptions.cs`
- `backend/SmartFarm.Application/Common/Exceptions/DeviceCommandCreationDisabledException.cs`
- `backend/SmartFarm.Application/Services/DeviceCommandService.cs`
- `backend/SmartFarm.Infrastructure/DependencyInjection.cs`
- `backend/SmartFarm.WebAPI/Controllers/HealthController.cs`
- `backend/SmartFarm.WebAPI/Middlewares/GlobalExceptionMiddleware.cs`
- `backend/SmartFarm.WebAPI/appsettings.Development.json`
- Tests: `BackendEndpointsTests.cs`, `DeviceCommandDispatchTests.cs`, `GlobalExceptionMiddlewareTests.cs`, `HealthControllerReadinessTests.cs`

**Frontend:**

- `.env.example`, `src/vite-env.d.ts`
- `src/config/control-mode.ts`, `src/config/api-base-url.ts` và tests
- `PumpControl.tsx`/test, `Irrigation/index.tsx`/test, `Commands/index.tsx`/test
- `Dashboard/index.tsx`, `Dashboard/display-format.ts` và tests
- `SignalRContext.tsx`, `api-client.ts`, `signalr-service.ts`

**Demo setup/docs:**

- `.ai/Start_Fresh_E2E_Frontend.ps1`
- `docs/telemetry-only-demo.md`
- Báo cáo này.

Các thay đổi working-tree khác đã tồn tại từ trước được giữ nguyên; không commit/push/merge.

## 5. Rủi ro còn lại

- Browser MCP smoke, runtime `/health/ready`, SQL write-rejection verification và realtime/reload trên trình duyệt chưa được chạy trong lượt này. Cần chạy sau khi operator mở Backend E2E đúng Fresh DB và frontend launcher vượt preflight.
- 16 SQL fixture tests chưa chạy; không khẳng định persistence/runtime API đã chứng minh bằng DB trong sprint.
- Vite bundle-size cảnh báo còn tồn tại; code splitting là việc tối ưu riêng, không ảnh hưởng test/build PASS.
- Google Sign-In localhost từng trả 403; chưa đổi OAuth config.
- Credential MQTT ESP32 từng bị lộ vẫn là rủi ro chưa giải quyết; không tuyên bố đã rotate/an toàn.
- Bản firmware telemetry-only không cung cấp calibrated SoilMoisture hoặc WaterTemperature; trạng thái bơm vật lý không được xác minh. Điều khiển vật lý tiếp tục NO-GO.

## 6. Verdict

- **Source remediation:** PASS.
- **Backend/frontend automated tests:** PASS.
- **SQL integration và actual Browser E2E:** BLOCKED / NOT RUN.
- **Local telemetry-only demo:** **CONDITIONAL GO** khi launcher xác nhận health của đúng Fresh E2E database, MQTT subscription và hai command flags đều disabled; sau đó cần Browser smoke trên Chrome để đóng vòng runtime.
- **Pump/relay control:** **NO-GO**.
