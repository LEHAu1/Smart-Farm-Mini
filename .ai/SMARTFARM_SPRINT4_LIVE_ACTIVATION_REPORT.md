# Smart Farm Mini — Sprint 4 Final Closure & PR Delivery

**Ngày:** 05/12/2026 (Asia/Saigon)
**Nhánh:** `feature/sensor-analytics-alerts`
**HEAD kiểm tra:** `ebeb3eafc6992fe069a68372a3d37637f627b648`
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
| Targeted Browser sau restart | **BLOCKED** — Chrome bridge không trusted; không bypass |
| PR publication / merge | **BLOCKED** — chưa hoàn tất Browser gate và CI chưa chạy |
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

- Browser MCP được thử sau restart nhưng trả `privileged native pipe bridge is not available; browser-client is not trusted`. Không dùng connector/automation khác để vượt trust boundary.
- Vì vậy các check post-restart sau **chưa chạy**: authenticated Dashboard/Device Detail/Sensors/Alerts, 30-day aggregate API qua UI, SignalR reconnect, session/readings sau refresh, expired command UI và irrigation controls.
- HTTP smoke bằng host trả SPA HTML 200 cho `/`, `/alerts`, `/sensors`; đây không thay thế Browser acceptance.
- Browser evidence cũ vẫn được giữ trong `.ai/SMARTFARM_SPRINT4_ANALYTICS_ALERTS_REPORT.md`; owner-specific Browser view FARM-ESP32-003 không chạy do user hiện tại không sở hữu thiết bị. SQL owner-scope fixture PASS và live SQL/runtime alert evidence có sẵn.

## Git và PR

- Branch `feature/sensor-analytics-alerts`, HEAD `ebeb3eafc6992fe069a68372a3d37637f627b648`. Local ref snapshot khi kiểm tra: 2 commits ahead, 0 behind `origin/develop`; chưa fetch mới trong closure này.
- Working tree còn các Sprint 4 source/test/docs changes chưa commit. Không commit, push, tạo PR hoặc merge khi Browser gate chưa đạt; CI chưa có kết quả.
- PR dự kiến: **Complete sensor analytics, telemetry alerts and monitoring runtime.** Sau khi Browser MCP được trust lại: chạy targeted checks, final fetch/diff/secret scan, tạo logical local commits, push không force, tạo PR vào develop, kiểm tra CI/reviews/mergeability rồi merge theo branch protection.

## Sprint status

- `MONITORING_SOFTWARE_COMPLETE=YES`
- `MONITORING_RUNTIME_COMPLETE=YES`
- `FULL_SENSOR_INTEGRATION_COMPLETE=NO` — physical soil calibration chưa có ADC mẫu khô/ẩm thực nghiệm.
- `SPRINT_3B_PHYSICAL_CALIBRATION=DEFERRED`
- `SPRINT_4_COMPLETE=NO` — Browser post-restart release gate còn BLOCKED.
- `ACTUATOR_CONTROL=NO-GO`
- `PR_NUMBER=None`; `PR_URL=None`; `LATEST_CI=NOT RUN`; `PR_MERGED=NO`.
- `NEXT_SPRINT_BRANCH=NOT CREATED` — chỉ tạo `feature/camera-monitoring` từ develop sau Sprint 4 merge.
- Camera source survey/backlog chưa chạy; không giả định camera hardware sẵn có.
