# Smart Farm Mini — Final Configuration Hotfix & PR Delivery

**Ngày:** 04/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration`
**Kết quả:** Configuration hotfix đã triển khai; Backend normal Development đã được khởi động và kiểm tra. Fresh authentication chưa xác minh.

## 1. Root cause

Ở revision trước hotfix, `DependencyInjection` lấy `DeviceCommandQueueOptions` từ section `Mqtt`, trong khi option này thuộc về queue. Development JSON có `Mqtt:CommandCreationEnabled=false`, nên cờ đó được bind ở revision cũ; tuy nhiên các override đặt đúng tên `CommandQueue:CommandCreationEnabled` không được áp dụng. Đồng thời `CommandCreationEnabled` mặc định là `true`, vì vậy khi key không có hoặc sai định dạng, API có thể ghi một command Pending dù dispatch đang tắt.

`CommandDispatchEnabled` đã mặc định false. `AcknowledgementTopicFilter` lại mặc định là wildcard ACK topic; thiếu cấu hình có thể làm bật subscription ACK. Hotfix tách section và fail-closed cả ba hành vi.

## 2. Configuration changes

- Bind `CommandQueue:CommandCreationEnabled` và `CommandQueue:PendingCommandExpiryMinutes` từ section `CommandQueue`.
- Đặt `CommandCreationEnabled=false` mặc định; giá trị thiếu hoặc sai định dạng giữ nguyên false.
- Đặt `CommandDispatchEnabled=false` mặc định.
- Đặt ACK topic filter mặc định rỗng.
- Cả `http` và `https` Development launch profiles ghim creation=false, dispatch=false và ACK filter rỗng. Normal launch không phụ thuộc biến tạm trong shell.
- `appsettings.json` và `appsettings.Development.json` dùng đúng section. Xóa key command creation khỏi `Mqtt`; README và demo guide đã được cập nhật.
- Fresh E2E và legacy E2E launchers truyền queue flag đúng tên và kiểm tra health trước khi báo sẵn sàng. Không chạy launcher E2E trong lượt này.
- User Secrets được kiểm tra bằng kết quả boolean/đích DB; không in password/JWT. Secret không chứa `CommandQueue:CommandCreationEnabled`; các giá trị dispatch và ACK đang an toàn. Connection string secret được xác nhận trỏ LocalDB `SmartFarmMiniDb`.

## 3. Fail-closed and command safety

- Test service hiện có xác nhận command creation bị từ chối trước khi gọi repository.
- Test controller/middleware hiện có xác nhận lỗi HTTP 409 với mã `DEVICE_COMMANDS_DISABLED`.
- Dispatcher telemetry-only hiện có test không truy vấn, claim hoặc publish command khi dispatch tắt.
- Không gửi request command thật, không publish MQTT command. SQL trước và sau startup đều cho thấy 5 command, tất cả Pending, tổng attempts=0 và không có lease.
- Không chạy migration, không sửa schema, không flash firmware và không tác động relay/bơm.

## 4. Regression results

- Configuration tests mới/chỉnh: **5/5 PASS**. Bao gồm Development JSON, DI binding, thiếu/sai config, legacy `Mqtt:CommandCreationEnabled` bị bỏ qua, precedence của safe overrides, và launch profiles.
- Backend unit suite: **192 passed, 16 skipped, 0 failed** (208 total). Các SQL integration tests opt-in được skip; không kết nối fixture hoặc DB để chạy test.
- `dotnet ef migrations has-pending-model-changes`: **không có model changes**.
- Frontend source không đổi trong hotfix này; frontend tests/typecheck/build không chạy lại. Baseline gần nhất được ghi nhận trong progress là 80 tests, typecheck/build PASS.
- Startup phát warning EF hiện hữu về `DeviceCommand.Status` database default và sentinel. Không sửa vì cần model/schema review riêng; không tạo migration cho hotfix.

## 5. Normal Development startup and database/MQTT evidence

Đã khởi động bằng lệnh bình thường, không thêm command-safety override tại dòng lệnh:

```text
dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http
```

`/health/ready` trả:

| Trường | Kết quả |
|---|---|
| status / database | Ready / Ready |
| databaseName | `SmartFarmMiniDb` |
| mqttBroker | Connected |
| MQTT | TLS, port 8883; username là principal Backend |
| telemetryTopicFilter | `smartfarm/device/FARM-ESP32-001/telemetry` |
| telemetrySubscription | GrantedQoS1 |
| telemetryReady / device active | true / true |
| commandCreationEnabled | false |
| commandDispatchEnabled | false |
| acknowledgementSubscriptionEnabled | false |

Read-only SQL kiểm tra cùng LocalDB instance xác nhận bảy migration history records đã áp dụng, gồm `20261125012849_AddDeviceCommandDispatchLeases`; `dotnet ef migrations list` không hiển thị migration Pending. `has-pending-model-changes` báo model đồng bộ.

Readings tăng từ **8.802 lên 8.811** sau khi Backend nhận telemetry mới. `FARM-ESP32-001` online và LastSeen cập nhật. Trước và sau startup: 3 devices, 5 commands; command statuses/attempts/lease không đổi. Không có SQL `UPDATE` nào ngoài hoạt động heartbeat bình thường của ứng dụng; heartbeat có thể cập nhật `IsOnline` dựa trên telemetry.

## 6. Authentication and Browser QA

Browser MCP kết nối được Chrome. `/login` render form và iframe scene; không có màn trắng trong snapshot. Console ghi hai lỗi font CORS từ iframe scene, không thấy uncaught React render exception trong lượt kiểm tra.

Snapshot đầu tiên vô tình trả nội dung autofill của form đăng nhập vào tool output. Giá trị không được dùng, gửi, lưu vào báo cáo hoặc lặp lại. Form đã được xóa trước snapshot tiếp theo. Do credential đã xuất hiện trong output công cụ, cần coi là lộ và xoay vòng nếu còn hoạt động.

Không submit form. Fresh login, dashboard sau login, logout/protected route và browser Network persistence **AUTH_VERIFICATION_PENDING / NOT VERIFIED**. Cần operator đăng nhập thủ công bằng credential hợp lệ sau khi credential autofill được xử lý; không gửi password/token trong chat. Dashboard/SignalR sau lần restart này chưa được xác minh qua browser.

## 7. Files changed

- Backend configuration: `DeviceCommandQueueOptions.cs`, `DependencyInjection.cs`, `MqttBrokerSettings.cs`, `appsettings.json`, `appsettings.Development.json`, `Properties/launchSettings.json`.
- Backend tests: `DevelopmentMqttConfigurationTests.cs`, `DeviceCommandDispatchTests.cs`, `MqttPendingCommandDispatcherTests.cs`, `SmartFarm.UnitTests.csproj`.
- SQL fixture test setup: `MqttCommandLeaseSqlServerIntegrationTests.cs` now explicitly opts in to command creation for its non-telemetry test case; the integration test itself remained skipped in this run.
- E2E launchers: `.ai/Start_Fresh_E2E_Backend.ps1`, `.ai/Start_ESP32_Backend_E2E.ps1`.
- Documentation: `README.md`, `docs/telemetry-only-demo.md`, `.ai/PROGRESS.md`, `.ai/BACKLOG.md`, this report, and a correction note in `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`.

No credentials, user-secret files, database files, logs, or test result artifacts are intentionally included.

### Independent review

Independent QA reviewed the final source/config/test/docs diff, confirmed launch profile and launcher pins, DI binding, fail-closed defaults, and reported no source-level blocker. QA did not independently rerun the test suite or runtime checks; those results above are from this execution. The literal assignment/JWT/private-key scan returned zero matches across the 29 candidate paths.

## 8. Git / PR preparation

- Preserve branch `feature/development-runtime-integration` and all existing commits.
- Local hotfix commit requested: `fix(config): enforce disabled command creation in development`.
- Do not push or merge in this task.
- Suggested PR title: **Harden Development telemetry-only command configuration**.
- Suggested PR description:

  > Move command creation settings to the `CommandQueue` section and default command creation, dispatch, and ACK subscription to disabled. Pin the safety flags in normal Development launch profiles and E2E launchers. Add DI/configuration tests for missing, invalid, legacy, and precedence cases. Backend unit tests: 192 passed, 16 skipped. No database migration or firmware change. Normal Development health reports SmartFarmMiniDb Ready, MQTT telemetry GrantedQoS1, and both command flags disabled. Fresh login was not verified; a browser autofill credential appeared in tool output and must be treated as exposed. Pump/relay control remains NO-GO.

## 9. Remaining blockers and verdicts

- Fresh login/dashboard verification awaits a safe manual login and handling of the autofill credential exposure.
- Browser reports iframe font CORS errors; not a login crash, but still a visual technical debt item.
- The existing EF `CommandStatus` sentinel warning remains for a separate review.
- Soil calibration and pump/relay control remain outside this hotfix; ACTUATOR_CONTROL stays NO-GO.

| Verdict | Status |
|---|---|
| CONFIGURATION_SAFETY | **PASS** |
| DEVELOPMENT_RUNTIME | **PASS** — normal startup, health, MQTT and telemetry persistence verified |
| AUTH | **AUTH_VERIFICATION_PENDING** |
| READY_FOR_PR | **BLOCKED** pending safe handling of exposed autofill credential and fresh authentication evidence |
| ACTUATOR_CONTROL | **NO-GO** |
