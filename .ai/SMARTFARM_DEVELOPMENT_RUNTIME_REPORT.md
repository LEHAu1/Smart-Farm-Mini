# Báo cáo tích hợp Development Runtime — Smart Farm Mini

**Ngày xác minh:** 02/12/2026
**Nhánh:** `feature/development-runtime-integration` (tạo từ `develop`)
**Database được cho phép:** `SmartFarmMiniDb` trên `(localdb)\MSSQLLocalDB`
**Backend:** `http://127.0.0.1:5205`
**Frontend:** `http://127.0.0.1:5173`

## Kết luận

**DEVELOPMENT_RUNTIME_READY — PASS cho luồng telemetry-only.** Backend Development đã kết nối EMQX Cloud qua TLS, subscribe đúng topic của `FARM-ESP32-001`, nhận telemetry mới, lưu vào `SmartFarmMiniDb`; Dashboard hiển thị các mẫu mới và SignalR Connected. Tạo command và dispatch command vẫn bị tắt.

Kết luận này chỉ áp dụng cho luồng telemetry. Không kiểm thử điều khiển bơm/relay, không xác minh firmware vật lý hoặc quyền ACL tại EMQX trong lượt này.

## Nguyên nhân và sửa cấu hình

Development trước đó kết nối MQTT thành công nhưng `Mqtt:TelemetryTopicFilter` trong .NET User Secrets còn ghi đè bằng topic thử `smartfarm/test/cloud-connectivity`. Backend vì thế không nhận topic telemetry của thiết bị. `TelemetryDeviceCode` cũng chưa được đặt, khiến readiness check không thể xác nhận thiết bị.

Đã sửa `appsettings.Development.json` dùng topic `smartfarm/device/FARM-ESP32-001/telemetry` và `TelemetryDeviceCode=FARM-ESP32-001`. Đã xóa riêng khóa User Secret không nhạy cảm `Mqtt:TelemetryTopicFilter` cũ để giá trị Development trong JSON có hiệu lực. MQTT password và JWT secret vẫn nằm trong User Secrets; không được in hoặc đưa vào file cấu hình đã commit.

## Cấu hình runtime đã xác minh

| Hạng mục | Kết quả |
|---|---|
| Environment / profile | `Development`, profile `http`, cổng 5205 |
| Database hiệu lực | `SmartFarmMiniDb`, `Ready` |
| MQTT broker | EMQX Cloud, TLS bật, cổng 8883, principal Backend riêng |
| MQTT telemetry filter | `smartfarm/device/FARM-ESP32-001/telemetry` |
| Subscription | `GrantedQoS1` |
| Thiết bị | `FARM-ESP32-001` tồn tại, active; `telemetryReady=true` |
| ACK subscription | Tắt — filter rỗng |
| Command creation | `false` |
| Command dispatch | `false` |
| Mật khẩu trong `appsettings.Development.json` | Không có |
| Tự chạy migration khi startup | Không có `Database.Migrate`/`EnsureCreated` trong WebAPI startup |

Health endpoint `/health/ready` trả HTTP 200, `status=Ready`, `databaseName=SmartFarmMiniDb`, `mqttBroker=Connected`, đúng host/port/TLS, đúng topic, `GrantedQoS1`, hai command flags `false`, ACK subscription disabled và `telemetryReady=true`.

## Bằng chứng nhận telemetry và lưu SQL

Các truy vấn SQL chỉ đọc trước/sau được chạy trên đúng `SmartFarmMiniDb`. Trước khi Backend Development nhận telemetry, thiết bị đang offline, có 3.613 readings và mẫu mới nhất là 22/11/2026. Sau khi Backend kết nối đúng topic:

- `FARM-ESP32-001` chuyển `IsOnline=0` sang `IsOnline=1`; `LastSeenAtUtc=2026-12-02T09:15:35.5271379Z`.
- Tổng readings tăng từ **3.613 lên 3.637** (**+24**). Đây là ghi telemetry tự nhiên do Backend nhận, nằm trong phạm vi được cho phép; không có thao tác SQL ghi thủ công.
- Mẫu gần nhất lúc `2026-12-02T09:16:05Z`: AirTemperature **24,40 °C**, AirHumidity **74,60%**, WaterLevel **100%**. Mẫu SoilMoisture mới không được xác nhận; Dashboard tiếp tục ghi “Chưa hiệu chuẩn”.
- Trạng thái tổng hợp của 5 DeviceCommands giữ nguyên: cả 5 vẫn có `Status=1` trước/sau. Không tạo, publish, claim hoặc dispatch command trong lượt này.

Không chạy migration, seed, reassignment hoặc thay đổi schema. Bảng `dbo.__EFMigrationsHistory` vẫn thiếu theo kiểm tra lịch sử trước đó; đây là vấn đề lineage cần xử lý riêng, nhưng không ngăn ứng dụng hiện tại khởi động và lưu telemetry theo schema đang có. Không chạy `dotnet ef database update` như một phần của quy trình Development này.

## Frontend và Browser MCP

Vite Development chạy từ `frontend/smartfarm-web` tại cổng 5173. `.env.local` trỏ tới `http://localhost:5205`; không bật `VITE_E2E_MODE` hoặc `VITE_CONTROL_DISABLED`. HTTP GET `/`, `/login` trả 200 và SPA HTML. Browser MCP mở Dashboard thực tế tại `/dashboard`.

Network ghi nhận các REST request tới Backend 5205 (`Dashboard/summary`, `system-health`, `Devices`, `sensors/latest`) trả 200. Dashboard hiển thị:

- Gateway và MQTT Connected; SignalR Connected.
- `Air Temp 24.4 °C`, `Air Humidity 74.6%`, `Water Level Đủ nước`.
- “LIVE” và timestamp cập nhật; sau F5, giá trị/timestamp được khôi phục từ dữ liệu lưu.
- Soil Moisture “Chưa hiệu chuẩn”, Water Temp “Chưa tích hợp”.

Trong lúc reload, token truy cập cũ khiến một số lần `/api/Auth/me` và SignalR negotiate trả 401; quy trình refresh-token trả 200, các `/api/Auth/me` sau đó trả 200, SignalR negotiate tiếp theo trả 200 và giao diện hiển thị Connected. Đây là lần khôi phục session, không còn là lỗi kết nối thường trực. Console còn cảnh báo font trong iframe cảnh 3D bị CORS do origin `null`; đây là lỗi asset trang trí, không làm gián đoạn Dashboard/API/telemetry.

Ở lần kiểm tra telemetry ban đầu, Browser MCP dùng session đã có sẵn; refresh-token thành công và SignalR kết nối. Trong lượt finalization sau restart, đã thử fresh login riêng; kết quả là HTTP 401 như ghi ở addendum bên dưới, vì vậy chưa có bằng chứng đăng nhập mới thành công.

## Thay đổi trong repository

- `backend/SmartFarm.WebAPI/appsettings.Development.json`: topic telemetry, DeviceCode và định dạng ClientId.
- `backend/SmartFarm.UnitTests/Services/DevelopmentMqttConfigurationTests.cs`: kiểm tra cấu hình Development, topic, DeviceCode, TLS, ACK/command safety và không có password trong JSON.
- `backend/SmartFarm.UnitTests/SmartFarm.UnitTests.csproj`: đưa JSON cấu hình Development vào test output.
- `README.md`: hướng dẫn User Secrets, chạy Development trên 5205/5173, health preflight và tách biệt launcher Fresh E2E.
- User Secrets local: xóa khóa topic test cũ; không sửa password, JWT hoặc E2E password.

Các thay đổi giao diện và báo cáo login hotfix đã tồn tại trong working tree từ trước sprint này; được giữ nguyên, không gộp/xóa trong công việc Development.

## Kiểm thử và QA

| Kiểm tra | Kết quả |
|---|---|
| Backend unit tests | **188 passed, 16 skipped, 0 failed** (204 total). Các bài SQL lease opt-in bị skip; không truy cập fixture DB trong lượt test này. |
| Frontend unit tests | **80 passed** |
| Frontend typecheck | **PASS** |
| Frontend production build | **PASS**; còn cảnh báo bundle 3D lớn đã biết |
| JSON cấu hình / test cấu hình Development | **PASS** |
| `git diff --check` | **PASS** |
| Browser Dashboard runtime | **PASS** cho REST, dữ liệu hiển thị, SignalR Connected và refresh persistence |
| SQL telemetry persistence | **PASS**; SELECT-only xác nhận 24 readings mới sau khi Backend chạy đúng topic |
| Independent QA | **PASS** cho review cấu hình, tách biệt E2E và command-safety; reviewer không truy cập DB/MQTT |

Các bài test tự động được chạy với SQL lease integration opt-in bị tắt; kết quả unit tests không được dùng thay cho bằng chứng SQL runtime ở trên. SQL runtime được kiểm tra riêng bằng SELECT-only sau khi Backend nhận telemetry.

## Rủi ro và giới hạn còn lại

- `SmartFarmMiniDb` chưa có `dbo.__EFMigrationsHistory`; migration lineage chưa được reconcile. Không sửa trong task này.
- Browser Console có cảnh báo font CORS bên trong iframe cảnh 3D; chức năng API và telemetry vẫn hoạt động.
- SoilMoisture chưa có hiệu chuẩn hợp lệ; không hiển thị phần trăm giả.
- Không kiểm tra lại ACL EMQX, không phát command, không điều khiển phần cứng và không flash firmware.
- Dashboard hiển thị giá trị thực nhận; nguồn MQTT được định danh theo DeviceCode/topic, không phải chứng thực danh tính vật lý độc lập.

## Hướng dẫn chạy Development

Từ thư mục gốc repository:

```powershell
dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http
```

Mở terminal thứ hai:

```powershell
cd frontend/smartfarm-web
npm ci
npm run dev -- --strictPort
```

Mở `http://127.0.0.1:5173/dashboard`. Trước khi để Backend nhận telemetry, kiểm tra `/health/ready` và xác nhận đúng database, MQTT topic/subscription và hai command flags đều `false`. Fresh E2E launchers/cổng 5206/database Fresh E2E vẫn là môi trường riêng, không dùng cho Development.

**Không commit, push hoặc merge trong sprint này.**

## Finalization addendum — restart verification, 02/12/2026

Backend and Vite were restarted using the normal Development commands after verifying their executable/working-directory identities. Post-restart `/health/ready` remained `Ready`: `SmartFarmMiniDb`, EMQX TLS/8883 Connected, exact device telemetry topic, `GrantedQoS1`, telemetryReady=true, command creation/dispatch=false and ACK subscription disabled. GET `/`, `/login`, `/dashboard` all returned HTTP 200 SPA HTML. Browser MCP showed REST calls to Backend 5205 returning 200 and SignalR negotiate succeeding after the browser session refreshed its expired access token.

After restart, the read-only SQL snapshot showed `FARM-ESP32-001` online and its readings increased from 3,823 to 3,967; latest seen was `2026-12-02T09:34:15.8728806Z`. The 5 existing command rows remained in `Status=1`. Dashboard showed current air temperature/humidity and binary water state, plus `Real-time: Connected`; reload restored the persisted values/timestamp.

A fresh login attempt in a new Browser MCP tab returned HTTP 401 and the generic invalid-account/password message. The page stayed rendered; this is **not** a successful login test. A Browser MCP snapshot also emitted a browser-autofilled test credential once in tool output. Its value is intentionally omitted from this report and all repository files; treat it as exposed and rotate it if still in use. Fresh login remains blocked until a valid Development test account is authorized.

### Heartbeat observation after continued runtime

A later read-only SELECT at `2026-12-02T09:37:06Z` showed 4,018 total readings and the latest temperature/humidity/water readings at that time (24.10 °C, 73.60%, WaterLevel 100%). The heartbeat service subsequently marked the device Offline; Browser MCP showed Online 0 / Offline 1, retained the latest values with a last-seen timestamp, while MQTT and SignalR remained Connected. This confirms stale/offline presentation and distinguishes a successful earlier telemetry flow from continuous device availability.

### Kết quả sau vòng chạy unit tests cuối

Backend được restart lại sau khi suite hoàn tất: 188 passed, 16 skipped, 0 failed; SQL integration opt-in tắt. `/health/ready` lại Ready, MQTT Connected và GrantedQoS1, command flags false. SQL SELECT-only sau restart ghi nhận 4.147 readings, `FARM-ESP32-001` online, `LastSeenAtUtc=2026-12-02T15:28:35.8409835Z`; sensor SELECT lúc 15:28:25Z: 28.4°C, 73.5%, WaterLevel 100%; năm command records vẫn `Status=1`. Browser MCP sau restart hiển thị MQTT/SignalR Connected và readings mới. Đây là bằng chứng telemetry tiếp tục tới DB/Dashboard sau restart cuối.