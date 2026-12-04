# Smart Farm Mini — Sprint 4: Sensor Analytics & Alerts

**Ngày:** 04/12/2026
**Branch:** `feature/sensor-analytics-alerts
**Baseline:** `4e6dc7c756c0a7387a5304eb41c8870b47bee5be

## Tóm tắ

Sprint 4 bổ sung phân tích lịch sử theo giờ và cảnh báo telemetry. Sprint 4B đã hoàn thành full Backend/SQL regression và worker runtime trên clone riêng; chưa xác minh được UI bằng Browser MCP. Hai background writer vẫn tắt trên Development và migration 8 chưa áp dụng lên `SmartFarmMiniDb`. Không gửi MQTT command, không flash hoặc điều khiển phần cứng.

## Kiểm tra ban đầu

- API history thô giới hạn 7 ngày; giao diện trước đó gửi cả lựa chọn 30 ngày tới API này.
- API aggregate đã tồn tại nhưng chưa có worker tạo bucket.
- WaterLevel là trạng thái nhị phân của phao.
- Alerts API đã có danh sách/phân trang/xác nhận thủ công, nhưng chưa có bộ đánh giá telemetry và giao diện dùng sai tên pagination.
- SoilMoisture chưa có hiệu chuẩn vật lý; WaterTemperature chưa tích hợp phần cứng.

## Thiết kế và thay đổi

### Sensor history và aggregation

- History thô tiếp tục giới hạn 7 ngày; `/api/devices/{deviceId}/sensors/aggregates` hỗ trợ tối đa 90 ngày.
- Chỉ trả các bucket UTC đủ một giờ nằm trọn trong khoảng truy vấn. Không tạo dòng giả cho giờ không có reading.
- Worker tính Min/Max/Average/Count từ readings thô, chia batch tối đa 24 giờ. SQL `MERGE ... WITH (HOLDLOCK)` dựa vào unique key hiện có `(DeviceId, SensorType, HourBucket)` để xử lý lặp và cạnh tranh nhiều worker.
- Backfill khi worker được bật: tối đa 90 ngày. Worker tính lại 48 giờ gần nhất mỗi 15 phút để nhận telemetry đến trễ; reading cũ hơn cửa sổ này được tính lại ở lần backfill khi worker khởi động, không bảo đảm cập nhật tức thời.
- API trả `avgValue: null` cho WaterLevel. UI dùng Min/Max để trình bày trạng thái; bucket có cả 0 và 100 được thể hiện là khoảng chuyển trạng thái không rõ thứ tự, không phải phần trăm bồn.
- Quyền sở hữu thiết bị tiếp tục được kiểm tra ở controller; khoảng truy vấn aggregate bị giới hạn 90 ngày.

### Alert engine

- Cảnh báo offline tái sử dụng ngưỡng `Mqtt:DeviceOfflineAfterSeconds` (mặc định 90 giây).
- Low-water chỉ nhận `WaterLevel=0`, yêu cầu ổn định qua debounce mặc định 30 giây; `WaterLevel=100` là hồi phục. Giá trị trung gian hoặc telemetry cũ không được xem là thiếu nước.
- Stale-data mặc định 300 giây, chỉ áp dụng AirTemperature, AirHumidity và WaterLevel khi thiết bị online. SoilMoisture chưa hiệu chuẩn và WaterTemperature chưa tích hợp bị loại khỏi đánh giá.
- Worker đánh giá từng trang thiết bị có giới hạn, luân phiên qua các trang; dùng `TimeProvider` để test thời gian.
- `ResolutionType` phân biệt `ManualAcknowledgement` và `ConditionRecovered`; `ConditionRecoveredAtUtc` ghi hồi phục ngay cả khi cảnh báo đã được xác nhận thủ công. Xác nhận thủ công không tự khẳng định sensor đã hồi phục.
- Migration `20261204120000_AddTelemetryAlertResolutionAndActiveIndex` thêm hai cột nullable và unique filtered index cho một cảnh báo unresolved trên mỗi `(DeviceId, AlertCode)`. Migration dừng bằng `THROW` nếu gặp duplicate cũ; không tự xóa hay sửa dữ liệu lịch sử.
- `GET /api/alerts` hỗ trợ `pageIndex` một-based, `pageSize`, `deviceId`, `alertCode`, `severity`, `isResolved`. Phân quyền theo owner vẫn được giữ.
- `GET /api/alerts/summary` nhận cùng các bộ lọc `deviceId`, `alertCode`, `severity`, `isResolved`; summary phản ánh đúng tập cảnh báo trong danh sách. Khi xác nhận cảnh báo unresolved duy nhất ở một trang sau, UI lùi về trang trước và tải lại danh sách.

### Frontend

- Trang Sensors dùng readings thô cho 1h/6h/24h/7d và aggregate cho 30d; có device/sensor selector, retry, loading/error/empty states và CSV export.
- Min/Max/Average/Count dùng average có trọng số theo số mẫu. Khoảng dữ liệu thiếu vẫn là gap.
- WaterLevel dùng hiển thị bậc và trạng thái “Đủ nước”/“Thiếu nước”; giờ có cả hai trạng thái được chú thích là không rõ thứ tự.
- Không có soil reading đã hiệu chuẩn thì hiện “Chưa hiệu chuẩn”; WaterTemperature hiện “Chưa tích hợp” và không chọn làm biểu đồ.
- Trang Alerts gửi đúng `pageIndex`, có filter thiết bị/loại/mức độ/trạng thái; thay filter đưa về trang đầu. UI phân biệt xác nhận thủ công, hồi phục điều kiện và lịch sử cũ không rõ lý do.
- Các request cũ bị hủy/không được áp lên lựa chọn mới; không thêm dữ liệu giả vào Development.

## File đã thay đổi

- **Backend Application/Domain:** contracts và DTO sensor/alert, `SensorService`, aggregation math, alert evaluator/options, trạng thái resolution, dependency injection.
- **Backend Infrastructure:** aggregate repository, alert repository/configuration, EF model snapshot và migration `20261204120000_AddTelemetryAlertResolutionAndActiveIndex`.
- **Backend WebAPI:** `SensorsController`/`AlertsController` contracts, hai hosted workers, `Program.cs` registration/options, `appsettings.json` và `appsettings.Development.json`.
- **Backend tests:** sensor service/math/options, alert evaluation/service/controller, migration model snapshot, aggregation SQL integration và active-alert SQL concurrency.
- **Frontend:** `pages/Sensors/*`, `pages/Alerts/*`, `types/sensor.ts`, `types/alert.ts`.
- **Tài liệu:** `README.md`, `docs/frontend-api-mapping.md`, `.ai/PROGRESS.md`, `.ai/BACKLOG.md`.

## Database và runtime

- **Schema source:** có thay đổi — migration mới thêm `Alerts.ResolutionType`, `Alerts.ConditionRecoveredAtUtc` và filtered unique index.
- **Database thật:** chỉ read-only preflight trong Sprint 4B; không thay đổi schema, history hoặc dữ liệu của `SmartFarmMiniDb`.
- **SQL test:** hai integration tests dùng riêng các database LocalDB mới, collision-checked dạng `SmartFarmLeaseIT_{GUID}`, tự áp dụng migration hiện tại. Aggregation concurrency/idempotency 1/1 PASS; active-alert concurrency/restart visibility 1/1 PASS. Các fixture được giữ lại theo harness hiện có.
- `AlertEngine:Enabled=false`, `SensorAggregation:Enabled=false` và `RuntimeWorkers:EnableInDevelopment=false` trong cấu hình. Development cần opt-in toàn cục cùng cờ riêng của từng worker. Worker tắt không resolve repository; worker bật phải qua schema guard. **Không có worker mới chạy trên `SmartFarmMiniDb`.**
- Không tạo/dispatch command, không subscribe ACK, không publish MQTT, không flash hoặc điều khiển relay/bơm.

## Kiểm thử

| Kiểm tra | Kết quả | Bằng chứng / giới hạn |
|---|---|---|
| Backend build | PASS | `dotnet build` WebAPI, output riêng; NU1900 do không truy cập được NuGet vulnerability feed. |
| Backend full unit suite (Sprint 4 snapshot, superseded) | PASS | Clean source copy: **218 passed, 18 skipped, 0 failed**; focused `BackendEndpointsTests` 29/29 PASS. Kết quả mới hơn trong addendum Sprint 4B: **250/250 PASS**, gồm SQL opt-in fixtures và strict schema-guard case. |
| Aggregation SQL integration | PASS | **1/1** trên LocalDB disposable mới; kiểm tra concurrent recompute, idempotency, weighted average, late reading và không tạo bucket rỗng. |
| Alert SQL concurrency | PASS | **1/1** trên LocalDB disposable mới; hai repository instance cùng tạo một active alert và context mới đọc được kết quả duy nhất. |
| Frontend tests | PASS | **115/115**, 22 test files, gồm test filter consistency, summary refresh và quay về trang trước sau manual acknowledgement. Có cảnh báo jsdom `HTMLCanvasElement.getContext()` trong test scene cũ; không làm test fail. |
| Typecheck / build | PASS | `npm run build` sau các thay đổi cuối gồm typecheck. Vite vẫn báo bundle scene 3D lớn hơn 500 kB. |
| JSON / `git diff --check` | PASS | Hai appsettings parse được; diff check không có lỗi, chỉ cảnh báo line-ending CRLF/LF của hai trang frontend. |
| Browser MCP | BLOCKED | Chrome báo `privileged native pipe bridge is not available; browser-client is not trusted`; localhost call từ sandbox cũng bị OS từ chối. Không bypass. |
| Runtime DB/API/SignalR | NOT VERIFIED | Không mở/restart service, không dùng live DB; Browser MCP bị chặn. Không tuyên bố 30d runtime data hoặc alert realtime đã được xác minh. |

Workspace `dotnet test` full-run thử lại bị VSTest không kết nối được testhost sau 180 giây; tiến trình kết thúc với `Test Run Aborted`. Full-suite PASS ở trên được chạy riêng trên clean source copy bởi implementation agent, không được tính là independent backend rerun.

## Independent QA

- QA độc lập review source: **không còn P0/P1** sau khi sửa hiển thị recovery timestamp cho cảnh báo manual-ack.
- QA độc lập review thay đổi đồng bộ summary/filter và pagination; xác nhận P2 trang rỗng đã đóng. Alerts focused suite **9/9 PASS**, typecheck PASS.
- QA độc lập không thể chạy lại Backend/SQL trong môi trường của họ; Browser acceptance bị trust boundary chặn. Vì vậy đây là review source độc lập, không phải runtime verification độc lập.
- Late-arrival policy 48 giờ được ghi rõ; đọc đến muộn hơn có thể chỉ được tính lại khi worker backfill lúc khởi động.

## Ma trận verdic

| Trường | Kết quả |
|---|---|
| `SPRINT_4_SOFTWARE_COMPLETE` | YES — code và automated suites PASS; không bao gồm live runtime acceptance |
| `SENSOR_HISTORY` | PASS |
| `HOURLY_AGGREGATION` | PASS (unit + disposable SQL integration) |
| `THIRTY_DAY_HISTORY` | PASS (UI chọn aggregate endpoint; live browser chưa xác minh) |
| `SENSOR_STATISTICS` | PASS (weighted aggregate average/min/max/count tests) |
| `BINARY_WATER_HISTORY` | PASS |
| `OFFLINE_ALERTS` | PASS (create + recovery tests) |
| `LOW_WATER_ALERTS` | PASS (binary validation, debounce + recovery tests) |
| `STALE_DATA_ALERTS` | PASS (supported sensors, offline exclusion + recovery tests) |
| `ALERT_DEDUPLICATION` | PASS (filtered unique index + concurrent SQL fixture) |
| `ALERT_PAGINATION` | PASS (`pageIndex`, filters, reset-page và page-back sau acknowledgement tests) |
| `BACKEND_TEST_RESULTS` | Superseded by Sprint 4B: 250 passed / 0 skipped / 0 failed, including 20 SQL integration tests |
| `FRONTEND_TEST_RESULTS` | 115 passed; typecheck/build PASS; independent Alerts focused 9/9 PASS |
| `BROWSER_ACCEPTANCE_RESULTS` | BLOCKED — Browser MCP trust bridge unavailable |
| `INDEPENDENT_QA` | PARTIAL PASS — source review + frontend rerun PASS; backend rerun/runtime BLOCKED |
| `DATABASE_SCHEMA_CHANGED` | YES in source migration; NO live database modified |
| `LIVE_AGGREGATION_ACTIVATED` | NO |
| `LIVE_ALERT_ENGINE_ACTIVATED` | NO |
| `SPRINT_4_READY_FOR_PR` | Cập nhật ở Sprint 4B: YES cho code/tests; Browser acceptance vẫn BLOCKED và phải được ghi trong PR limitations |
| `SPRINT_3B_PHYSICAL_CALIBRATION` | DEFERRED |
| `MONITORING_MVP_COMPLETE` | NO — live alert/aggregate workers chưa được phê duyệt/kích hoạt |
| `ACTUATOR_CONTROL` | NO-GO |

## Việc còn lại và đề xuấ

1. Khôi phục Browser MCP trust bridge; chạy Sensors/Alerts smoke test trên Development với SQL SELECT-only.
2. Independent QA chạy lại full Backend suite và hai SQL fixture tests trên clean source copy.
3. Trước khi áp migration lên bất kỳ database nào, kiểm tra duplicate active alerts; migration sẽ fail-fast nếu có. Chỉ thực hiện sau approval riêng.
4. Chỉ sau phê duyệt riêng mới bật aggregation/alert workers trên Development; trước đó giữ nguyên false.
5. Giữ hiệu chuẩn đất vật lý ở trạng thái deferred cho đến khi có ADC mẫu thực nghiệm. Điều khiển bơm/relay tiếp tục NO-GO.

## Sprint 4B update — 05/12/2026

- Backend current-source build PASS; full suite cùng 20 SQL opt-in integration tests **250/250 PASS** trên clean copy và disposable LocalDB fixtures. Testhost trước đó bị sandbox loopback socket error 10013; Windows-host run có quyền đã chạy thành công.
- Live `SmartFarmMiniDb` preflight read-only: đúng 7 history records; migration 8 là pending duy nhất; unresolved duplicate groups = 0; không có alert/aggregate rows. Telemetry tiếp tục ghi trong quá trình quan sát; snapshot tăng theo thời gian.
- Backup COPY_ONLY/CHECKSUM + VERIFYONLY PASS; migration 8 được áp dụng riêng trên clone có 8 history records. Duplicate guard fail-fast PASS trên fixture khác; lịch sử và dữ liệu fixture được giữ nguyên. **Không migration live.**
- Worker activation default-off, cần global Development opt-in + per-worker flag; schema guard kiểm tra migration history, required physical columns/tables và đúng unique index/filter trước khi resolve repository. Isolated API trên clone: health Ready, 90/90 backfill batches, 63 aggregate buckets khớp raw SQL; restart idempotent. Clone tạo 4 fixture-derived alerts (offline/stale), không phải sự cố vật lý. MQTT disabled, command/ACK off.
- QA độc lập source review: không P0/P1; Browser/MCP và independent backend rerun không được QA agent chạy lại. Chrome bridge vẫn `browser-client is not trusted`.
- Live aggregation/alert writers chưa được bật; soil calibration vật lý DEFERRED; actuator control NO-GO. Xem `.ai/SMARTFARM_SPRINT4_RUNTIME_READINESS_REPORT.md` để biết kết quả chi tiết và trạng thái cuối.

**Sprint đề xuất tiếp theo:** khôi phục Browser MCP trust bridge; sau đó xin một phê duyệt duy nhất cho live migration/backfill/worker activation nếu operator đồng ý và preconditions vẫn đạt.
