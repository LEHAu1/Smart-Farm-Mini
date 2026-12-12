# Smart Farm Mini — Deadline Delivery Phase 3 Report

**Ngày:** 07/12/2026 (Asia/Saigon)
**Nhánh:** `integration/deadline-delivery`
**HEAD:** `adc0c985b3b67e4b3e9f088cc32a974b56b1496d`
**Runtime dùng cho acceptance:** Frontend `127.0.0.1:5173`, Backend `127.0.0.1:5291`, DB disposable `SmartFarmPhase2Runtime_20261207_A4B8C2`.

## Kết luận ngắn

- **Authenticated Browser software acceptance:** PASS trên runtime cô lập với hai tài khoản, device/camera/alert/rule và reading synthetic. Đây không phải bằng chứng telemetry thật từ ESP32.
- **Backend và SQL regression:** PASS — 346/346. SQL integration được bật tường minh và dùng fixture LocalDB duy nhất/disposable.
- **Frontend:** PASS — 146/146; typecheck và build PASS.
- **Migration rehearsal:** PASS cho đường nâng cấp từ schema tại migration #8 lên #11 trên database disposable, có dữ liệu User/Device/SensorReading kiểm tra bảo toàn. Không chạy migration trên DB dùng chung.
- **Firmware:** PlatformIO build-only cho ESP32 telemetry PASS với cấu hình ví dụ công khai; không flash. Host C++ tests cho safety core chưa chạy vì máy không có compiler host phù hợp.
- **Camera vật lý, hiệu chuẩn đất, relay/bơm vật lý:** NOT VERIFIED. `ACTUATOR_CONTROL: NO-GO`.
- **SmartFarmMiniDb/deployment:** BLOCKED/NOT TESTED trong checkpoint này; không truy cập, backup, migration hoặc ghi dữ liệu lên DB đó.

## 1. Isolation và runtime

Trước khi dùng runtime, DB identity được xác minh read-only: SQL Server LocalDB instance `LAPTOP-UKV16E8V\LOCALDB#30188F29`, `DB_NAME() = SmartFarmPhase2Runtime_20261207_A4B8C2`, trạng thái `ONLINE`, 11 migration records. Backend health sau khi khởi động cho thấy DB `Ready`, đúng tên fixture, MQTT `Disabled`, `commandCreationEnabled=false`, `commandDispatchEnabled=false`, `telemetryReady=false`. ACK subscription được để trống. Không có MQTT broker hoặc thiết bị vật lý được kết nối bởi Backend kiểm thử.

Backend và Frontend do kiểm thử khởi chạy đã được dừng sau khi hoàn tất. Không truy cập `SmartFarmMiniDb` hay các E2E database cũ. Không tạo command, publish MQTT, flash firmware hoặc thao tác relay/bơm.

### Dữ liệu fixture sau Browser acceptance

| Thành phần | Số lượng / trạng thái |
|---|---:|
| Test users | 6 (có 2 tài khoản Phase 3 tạo qua UI) |
| Devices | 3 (gồm 1 device Phase 3 synthetic) |
| SensorReadings | 8 synthetic, chỉ cho `SF-P3-20261207-A4B8C2` |
| Alerts | 1 synthetic QA warning, được resolve qua UI |
| Cameras / snapshots | 2 / 4, gồm synthetic test provider |
| Irrigation rules / evaluation history | 2 / 16; history dry-run |
| DeviceCommands | 0 |

SensorReadings được thêm riêng vào DB disposable bằng transaction có kiểm tra `DB_NAME`, DeviceId, DeviceCode, OwnerId và unique fixture MessageId. Có 3 AirTemperature (23.4–24.6°C), 3 AirHumidity (56–61%), 2 WaterLevel (100%). Chúng được gắn bằng MessageId `53000000-1207-4000-8000-000000000001` đến `...000008`; không đến từ MQTT và không được mô tả là sensor telemetry thật. AlertCode là `P3_SYNTHETIC_QA_ALERT_A4B8C2`; nội dung cũng ghi rõ synthetic.

## 2. Authenticated Browser MCP acceptance

Browser MCP điều khiển Chrome thật trên localhost. Hai test accounts được tạo bằng đăng ký UI; thông tin xác thực sinh trong phiên trình duyệt, không đưa password/token vào report. Tài khoản đầu tạo device synthetic `SF-P3-20261207-A4B8C2` và camera `Synthetic Phase 3 Camera`.

| Khu vực / thao tác | Kết quả | Bằng chứng và giới hạn |
|---|---|---|
| Register, fresh Login, `/api/auth/me`/dashboard session | PASS | Đăng ký và đăng nhập qua UI; refresh giữ phiên. |
| Dashboard, Sensors, persisted readings | PASS (synthetic fixture) | Nhiệt độ 24.6°C, RH 61%, WaterLevel “Water available”; timestamp còn sau refresh; thiết bị vẫn hiển thị Offline/stale. Không có realtime sensor event từ thiết bị. |
| Sensor history / trend / summary | PASS (synthetic fixture) | AirTemperature và AirHumidity mỗi loại 3 samples, chart và Avg/Min/Max hiện; WaterLevel 2 mẫu, hiển thị nhị phân. SoilMoisture “Not calibrated”; WaterTemperature “Not integrated”. |
| Alerts | PASS (synthetic fixture) | Warning được lọc/hiển thị, resolve qua UI; unresolved count đổi 1→0. Alert không phát sinh từ vật lý. |
| Camera detail / snapshot / preview / stream | PASS (synthetic provider only) | Snapshot 476 B JPEG được tạo và preview; UI nói rõ `TEST ONLY`, physical status vẫn Offline. Synthetic stream kết thúc sau một frame (“Camera stream ended”), không chứng minh continuous camera stream. |
| Irrigation | PASS (software dry-run only) | Rule và history hiển thị lý do an toàn; “No command created”; manual pump controls bị disable. Không có lệnh/actuator. |
| Commands, profile, settings, irrigation history | PASS (view/smoke) | Commands có banner telemetry-only, queue rỗng; profile/settings và empty history render. |
| Logout/protected route | PASS | Logout rồi mở `/dashboard` chuyển về `/login?returnUrl=%2Fdashboard`. |
| Account ownership isolation | PASS | Tài khoản thứ hai thấy 0 device/camera/alert. API thiết bị/rule/evaluation trả 403; camera và direct alert trả 404. Tài khoản thứ nhất vẫn thấy dữ liệu thuộc sở hữu mình. |
| SignalR | PASS (transport connection only) | UI báo SignalR Connected. Không coi đây là kiểm thử event telemetry vì MQTT bị tắt và readings được seed qua SQL. |

Chrome console ghi nhận lỗi Google OAuth do localhost không nằm trong origin allow-list của Google client, FedCM abort, cùng font Lexend relative URL/CORS từ scene iframe. Đây là lỗi riêng không làm trắng Login hoặc chặn email/password login. Các 403/404 trong console là kết quả mong đợi của cross-owner probes; không ghi nhận uncaught React crash trong các trang đã kiểm tra. Build có cảnh báo chunk lớn (`three-vendor` và scene vượt 500 kB). Test runner có cảnh báo jsdom `HTMLCanvasElement.getContext()` chưa implement.

### Browser screenshots

Các ảnh dưới đây được chụp bằng Browser MCP trong tài khoản test, không chứa password/token. Ảnh telemetry dùng fixture synthetic, camera là synthetic provider và irrigation là dry-run.

- [Dashboard — synthetic fixture](../docs/phase3-evidence/dashboard-synthetic-fixture.jpg)
- [Sensors — synthetic trend và offline/stale state](../docs/phase3-evidence/sensors-synthetic-fixture.jpg)
- [Camera — synthetic test provider](../docs/phase3-evidence/camera-synthetic-test-provider.jpg)
- [Irrigation — dry-run only](../docs/phase3-evidence/irrigation-dry-run-only.jpg)

## 3. Backend, frontend và regression

### Backend / SQL

- **346 passed, 0 failed, 0 skipped** khi bật `SMARTFARM_SQL_LEASE_TESTS=1` và `SMARTFARM_CAMERA_SQL_TESTS=1`.
- TRX: `.ai/phase3-runtime-temp/phase3-backend-upgrade-rerun.trx`.
- Hai test camera SQL cuối cùng sau assertion bảo toàn dữ liệu: **2/2 PASS**; test được agent QA độc lập rebuild/rerun trên unique disposable LocalDB.
- Các test SQL tạo DB test riêng và giữ lại theo fixture design; không dùng application connection string hoặc DB shared.

### Frontend

- **146/146 passed** (26 test files), direct Vitest run với cấu hình giới hạn workers.
- `npm run typecheck`: PASS.
- `npm run build`: PASS; còn warning chunk lớn nêu trên.

### Independent QA

- Agent QA độc lập đọc TRX và xác minh **346/346**; độc lập chạy 3 test trọng điểm (8→11 migration upgrade, camera rollback/reapply, automatic evaluation dry-run history) **3/3 PASS**.
- Sau khi thêm assertion owner/DeviceCode tồn tại sau rollback về #8, QA độc lập rebuild/rerun hai test Camera SQL mới nhất **2/2 PASS**.
- Không truy cập DB dùng chung, broker thật hoặc hardware.

### Firmware build và giới hạn safety core

- ESP32 telemetry `platformio run -e esp32dev`: **PASS**, build-only. `include/config.h` không tồn tại trước build; build tạm dùng `config.example.h` công khai và file tạm được xóa trong `finally`. Không đọc/in credential, không upload/flash.
- Thêm `actuator_safety_core.h` portable safety state machine và test source với fake output/store; core không có GPIO adapter, không nối với command handler, TelemetryOnly tiếp tục fail-closed. Do không có host C++ compiler (`g++`, `clang++`, `cl`) nên test executable **NOT RUN**. PlatformIO build không chứng minh test harness đã chạy hay relay/pump đã hoạt động.
- Không có kiểm tra board revision, relay GPIO/polarity, boot/reset output hoặc flow nước. **ACTUATOR_CONTROL: NO-GO**.

## 4. Migration/deployment readiness

Có 11 migration trong source. Test rehearsal nâng một DB disposable mới qua migration #1–#8, seed user/device/reading tại schema #8, rồi apply #9–#11. Test xác minh đủ 11 migration records, Cameras/CameraSnapshots và IrrigationEvaluationHistory, lease/manual columns, DeviceCode và SensorReading vẫn tồn tại. Đây là bằng chứng upgrade path source-level/disposable, không phải bằng chứng schema hiện tại của `SmartFarmMiniDb`.

EF-generated SQL #8→#11 được tạo để review tại `.ai/phase3-runtime-temp/phase3-migrations-8-to-11.sql` (5,352 bytes), SHA-256 `2B0C95C46BA4E2731430C920CCE3C0E5EDEF1329E2658855B829DE87912480BB`. Script chưa được chạy. Không có live preflight, backup, restore rehearsal từ bản sao DB dùng chung, schema diff hoặc rollback test trên DB live. Do đó chưa thể kết luận deployment readiness/activation. Cần authorization riêng cho bất kỳ preflight có kết nối, backup/restore hoặc thay đổi schema trên `SmartFarmMiniDb`.

## 5. Operator action list — phần cần hardware hoặc phê duyệt riêng

### ESP32-CAM/OV2640

Đã có board/programmer theo operator, nhưng model revision/COM/IP và hoạt động vật lý chưa xác minh. Tại repository root trên Windows:

```powershell
Get-CimInstance Win32_SerialPort | Select-Object DeviceID,Name,PNPDeviceID
pio device list
Set-Location .\firmware\esp32-camera
if (!(Test-Path .\include\camera_secrets.h)) { Copy-Item .\include\camera_secrets.example.h .\include\camera_secrets.h }
pio run -e ai_thinker_esp32cam
```

Không ghi secrets vào shell/history/chat. Chỉ khi operator xác nhận đúng AI-Thinker/OV2640, xác định COM, kiểm tra nguồn 5V/GND/U0R/U0T/pinout và **cấp phép flash riêng**, mới dùng:

```powershell
pio run -e ai_thinker_esp32cam -t upload --upload-port COMx
pio device monitor -p COMx -b 115200
```

GPIO0 nối GND chỉ khi vào upload mode; tháo jumper sau upload trước reset. Sau flash, lấy private IP từ router DHCP, chỉ truy cập trusted LAN: `/health` (unauthenticated), `/snapshot.jpg` và `/stream` (Bearer). Không port-forward/public exposure. Chưa có approval flash, nên không upload.

### YL-69 raw ADC calibration

Source hiện in `YL-69 raw ADC diagnostic: <n>`; mỗi telemetry cycle là trung bình 8 ADC samples trên GPIO34, cách nhau khoảng 10 giây. Trước khi cấp nguồn, xác minh AO không vượt giới hạn input board (tối đa 3.3V), common GND và probe/wiring. Không nối nếu chưa biết điện áp; không cho nước vào PCB/không dùng ngâm nước làm mốc.

Operator cần cung cấp tối thiểu 30 mẫu đất khô và 30 mẫu đất ẩm đại diện, cùng loại đất/độ sâu/độ nén, khoảng 5 phút mỗi trạng thái. Lưu CSV `condition,sample_index,recorded_at_local,adc_average,soil_type,probe_depth_cm,notes`; tính min/median/max/spread và overlap. Firmware không publish SoilMoisture % khi endpoints còn invalid. Không tự đặt endpoints; cần review số đo và approval trước khi ghi calibration vào ignored config, rồi approval riêng trước flash.

### Relay/pump

Không nối relay/pump. Firmware vẫn thiếu GPIO output adapter và command handler chưa tích hợp safety core. Trước khi xem xét bench test cần xác nhận board/wiring/polarity và hoàn thành unit tests host, command/ACK semantics, reset/boot OFF, max runtime, STOP priority, duplicate/expiry, water interlock và network loss. Sau đó mới yêu cầu approval riêng cho relay-only bench với pump ngắt.

## 6. Trạng thái Phase 3

| Gate | Trạng thái |
|---|---|
| Authenticated UI software acceptance trên disposable fixture | **PASS — synthetic-only** |
| Backend/Frontend regression | **PASS** |
| Source migration upgrade #8→#11 trên disposable fixture | **PASS** |
| Live database migration/deployment | **BLOCKED / NOT TESTED** — không truy cập hoặc thay đổi DB shared |
| ESP32 physical camera | **NOT VERIFIED** — cần nhận diện board/COM, flash approval và physical test |
| Soil moisture calibration | **NOT VERIFIED** — đang thiếu 30+30 mẫu ADC thực nghiệm |
| Relay/pump firmware/output | **NO-GO** — core chưa nối GPIO/command path, test host chưa chạy |
| MQTT/telemetry hardware E2E trong Phase 3 runtime | **NOT TESTED** — MQTT chủ ý disabled |
| Push, PR, CI | **NOT DONE** — không push/PR trong task này |

**Tổng thể:** software acceptance và isolated migration rehearsal hoàn tất; Phase 3 chưa hoàn tất phần hardware/live deployment. Giữ monitoring telemetry-only cho demo, không trình bày synthetic fixtures như hardware data. `ACTUATOR_CONTROL: NO-GO`.
