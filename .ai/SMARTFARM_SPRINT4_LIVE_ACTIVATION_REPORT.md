# Smart Farm Mini — Sprint 4 Final Closure & PR Delivery

**Ngày:** 05/12/2026 (Asia/Saigon)
**Nhánh:** `feature/sensor-analytics-alerts`
**HEAD kiểm tra trước delivery:** `ebeb3eafc6992fe069a68372a3d37637f627b648`
**Database runtime:** `SmartFarmMiniDb` trên `(localdb)\MSSQLLocalDB`

## Kết luận hiện tại

| Hạng mục | Kết quả |
|---|---|
| Independent Backend QA | **PASS** — build, config 6/6, non-SQL 231/231 |
| SQL ownership/pagination fixture | **PASS** — 1/1 trên LocalDB disposable riêng |
| Frontend regression | **PASS** — 129/129; typecheck/build PASS |
| Monitoring runtime `http-monitoring` | **PASS** — health Ready, workers Enabled, MQTT GrantedQoS1 |
| Live aggregation comparison | **PASS** — 87 expected / 87 actual, 0 missing/orphan/mismatch |
| Live alert engine | **PASS** — enabled; alert tạo trong thời gian API dừng đã tự resolve sau telemetry recovery |
| Targeted Browser sau restart | **PASS** — Dashboard, Device Detail, Sensors, aggregate, Alerts, refresh/session và irrigation safety được kiểm tra trên Chrome |
| PR publication | **PASS** — PR #63 is open; Backend and Frontend CI passed on current published head `d65bfaaf647d00ce59adab39006292889eeaac6a` |
| PR merge | **READY TO ATTEMPT** — Browser gate PASS; CI PASS; branch-protection API requirements could not be read by the GitHub integration |
| SoilMoisture physical calibration | **DEFERRED** |
| Actuator control | **NO-GO** |

## Maintenance preflight và database baseline

- Operator cho biết không có terminal Backend đang mở. Cổng 5205 được xác minh trống trước start; không còn WebAPI session trong database. Backend cũ đã dừng graceful bằng Ctrl+C một lần trên đúng console/process đã xác định.
- SQL identity: `LAPTOP-UKV16E8V\LOCALDB#8820EF56`; database `SmartFarmMiniDb`. Read-only preflight cho thấy 8 migration history records.
- Trước start: reading counts — SensorType 1: 327; 2: 6,993; 3: 6,993; 5: 6,994. Hai alert groups: một `DEVICE_OFFLINE` đã resolved cho FARM-ESP32-001 và một unresolved cho FARM-ESP32-003.
- DeviceCommands baseline: 5 rows Status=Pending; attempts đều 0; không có dispatch lease.
- Không chạy migration, không cập nhật/xóa lịch sử, không tạo DeviceCommand, không gửi MQTT command/ACK, không thao tác actuator.

## Runtime profile và hậu kiểm

Khởi động đúng lệnh đã duyệt:

```powershell
dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http-monitoring
```

- `/health/ready` thực tế: `status=Ready`, database `SmartFarmMiniDb`/Ready, MQTT Connected TLS/8883, `smartfarm/device/FARM-ESP32-001/telemetry` GrantedQoS1, telemetryReady=true, device registered/active. `sensorAggregationStatus=Enabled`, `alertEngineStatus=Enabled`; `commandCreationEnabled=false`, `commandDispatchEnabled=false`, ACK subscription disabled.
- Startup logs cho thấy schema-history/guard queries, bounded offline evaluation và aggregate `MERGE ... HOLDLOCK`. Health worker states là Enabled sau schema gate thành công.
- Hậu kiểm SQL: FARM-ESP32-001 online; LastSeen mới. Reading counts tăng thêm 4 mỗi loại AirHumidity, AirTemperature và WaterLevel so với baseline. Không dùng telemetry giả.
- Đối chiếu độc lập toàn bộ bucket đã lưu trong cửa sổ backfill 90 ngày bằng cách nhóm lại raw `SensorReadings` theo cùng giờ UTC/công thức service: **87 expected, 87 actual, 0 missing, 0 orphan, 0 mismatched**. Duplicate aggregate keys = 0; duplicate unresolved alert keys = 0.
- Alert worker đã ghi nhận `DEVICE_OFFLINE` cho FARM-ESP32-001 trong khoảng gián đoạn API (maintenance), sau đó resolve condition khi telemetry mới về. Đây là quan sát runtime thật do maintenance window tạo ra; không phải alert giả. Alert FARM-ESP32-003 vẫn unresolved theo trạng thái offline trước đó.
- Sau start, 5 lệnh lịch sử vẫn Status=Pending, attempts 0, lease null và expiry có mặt. Không có command creation/dispatch/ACK.

## Test và kiểm tra độc lập

### Backend

- Independent agent chạy fresh WebAPI/test build: PASS; một cảnh báo NU1900 vì NuGet vulnerability feed không truy cập được.
- `DevelopmentMqttConfigurationTests`: 6/6 PASS.
- Backend non-SQL regression: 231/231 PASS, 0 skipped/failed.
- SQL test mới `AlertRepositoryOwnershipPaginationSqlIntegrationTests.OwnerScopeFiltersSummaryAndTwoPagesAreConsistent`: **1/1 PASS** độc lập theo TRX `OwnerPagination.trx`, unique `SmartFarmLeaseIT_<GUID>` fixture. Không truy cập SmartFarmMiniDb hoặc broker.
- Fixture có 18 alert của owner A, 4 alert của owner B; page 1/2 (15 + 3), deterministic ordering, không thiếu/trùng ID, total pages, summary parity, device filter/cross-owner alert-code isolation.
- Lịch sử 20 Sprint 4 SQL tests và full 250-test snapshot được tái sử dụng như historical evidence; không khẳng định đã chạy lại trong closure này.

### Frontend

- `npm run test`: **129/129 PASS**, 23 files.
- `npm run typecheck`: PASS.
- `npm run build`: PASS. Còn warning chunk 3D >500 kB và jsdom canvas `getContext()` warnings trong test; không làm fail.
- CSV tests xác minh BOM, header chính xác, timestamp UTC, numeric values, WaterLevel 0/100, missing-data gap, soil calibration effective time/cutoff. Bytes tải xuống qua Chrome không được thu trực tiếp.

### Independent QA / security

- QA độc lập review code, fixture, configuration, provenance guard và diff: không tìm thấy P0/P1; command creation/dispatch/ACK vẫn tắt; không có migration/firmware/dispatcher source changes trong delta này.
- Masked secret-pattern scan không phát hiện secret material. Các pattern trùng là tên trường biểu mẫu password như `CurrentPassword`/`NewPassword`, không có giá trị credential/token.
- `git diff --check`: PASS; chỉ có Git thông báo chuẩn hóa LF/CRLF.

## Browser acceptance

- Operator xác nhận đăng nhập thành công. Chrome xác nhận `FARM-ESP32-001` Online, timestamp đọc gần nhất, AirTemperature 30.0°C, AirHumidity khoảng 63%, SoilMoisture “Chưa hiệu chuẩn”, WaterLevel “Đủ nước”, WaterTemperature “Chưa tích hợp”.
- Sensors page hoạt động; chọn 30 ngày cho AirTemperature gọi authenticated `/api/devices/{id}/sensors/aggregates` và nhận HTTP 200. Alerts list và summary đều HTTP 200; trang hiển thị 3 alert đã resolve, không có unresolved alert trong account scope. Không acknowledge alert. Không truy cập FARM-ESP32-003 vì thiết bị không thuộc tài khoản.
- Refresh trên route được bảo vệ giữ session; Dashboard sau refresh tải lại readings/timestamp. SignalR hiển thị Connected sau page reconnect; Dashboard hiển thị WebAPI Healthy, MQTT Connected và SignalR Connected. Một render đầu sau backend recovery còn trạng thái cũ; reload cập nhật đúng.
- Irrigation page hiển thị cảnh báo telemetry-only; manual pump operation và rule changes bị disable, không có CTA điều khiển khả dụng. Dashboard báo irrigation idle và firmware chưa báo trạng thái bơm vật lý.
- Browser request log có 200 cho auth/me, dashboard, devices, sensor latest/history/aggregates, alerts, irrigation status/rules. Connection refused/timeout xảy ra trước khi Backend được bật; sau khi service Ready không thấy API 500. Console không ghi nhận uncaught React exception. Google Identity 403/FedCM và một font asset failure còn xuất hiện; password login demo thành công, nên OAuth warning được phân loại riêng.
- Read-only SQL hậu kiểm xác nhận 5 DeviceCommands còn Pending, đã quá hạn, attempts=0 và không có lease; không có command/ACK/hardware action.

## Git và PR

- PR #63: [Complete sensor analytics, telemetry alerts and monitoring runtime](https://github.com/LEHAu1/Smart-Farm-Mini/pull/63), target `develop`, state OPEN, not merged. Published head currently `d65bfaaf647d00ce59adab39006292889eeaac6a`.
- CI run `47500231368` on current published head: Frontend **success**, Backend **success**. No review submissions are present. The classic branch-protection endpoint returned 403 to the GitHub integration; the rulesets endpoint returned an empty list. Unreadable classic protection is not proof that no requirements exist.
- Local working tree contains closure documentation updates. After committing/pushing these docs, recheck CI against the new exact HEAD before attempting the standard merge.
- No merge has been performed yet.

## Sprint status

- `MONITORING_SOFTWARE_COMPLETE=YES`
- `MONITORING_RUNTIME_COMPLETE=YES`
- `FULL_SENSOR_INTEGRATION_COMPLETE=NO` — physical soil calibration chưa có ADC mẫu khô/ẩm thực nghiệm.
- `SPRINT_3B_PHYSICAL_CALIBRATION=DEFERRED`
- `SPRINT_4_BROWSER_ACCEPTANCE=PASS` — targeted post-restart checks completed after operator login.
- `SPRINT_4_COMPLETE=PENDING_PR_MERGE` — runtime/browser gates pass; GitHub merge requirements still need confirmation.
- `ACTUATOR_CONTROL=NO-GO`
- `PR_NUMBER=63`; `PR_URL=https://github.com/LEHAu1/Smart-Farm-Mini/pull/63`; `LATEST_CI=PASS on published head d65bfaaf`; `PR_MERGED=NO`.
- `NEXT_SPRINT_BRANCH=NOT CREATED` — chỉ tạo `feature/camera-monitoring` từ develop sau Sprint 4 merge.
- Camera source survey/backlog chưa chạy; không giả định camera hardware sẵn có.
