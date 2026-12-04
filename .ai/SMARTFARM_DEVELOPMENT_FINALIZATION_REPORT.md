# Smart Farm Mini — Báo cáo hoàn tất Development và readiness database

**Ngày:** 02/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration`
**Baseline:** `develop` / `ff0aa959c5f0a90f992141301a180cbddb6ced66`
**Database kiểm tra:** `SmartFarmMiniDb` trên `(localdb)\MSSQLLocalDB`

## Verdict

- **Development Runtime:** telemetry-only runtime PASS; tổng thể **BLOCKED để tuyên bố DEVELOPMENT_FINALIZED** vì chưa có fresh login thành công bằng Development test account hợp lệ, và cần xử lý credential autofill đã lộ như bên dưới.
- **Database:** **DATABASE_REHEARSAL_READY** nghĩa là đã có plan và inventory để xin phê duyệt tạo clone; rehearsal chưa chạy. Không thay đổi SmartFarmMiniDb.
- **Actuator control:** NO-GO. Command creation/dispatch disabled; pump/relay và automatic irrigation chưa hoạt động.

## 1. Runtime verification

Sau các lần restart bằng lệnh Development thường:

- Backend `/health/ready`: `Ready`, database đúng `SmartFarmMiniDb`, EMQX Cloud TLS/8883 Connected, telemetry topic `smartfarm/device/FARM-ESP32-001/telemetry`, `GrantedQoS1`, `telemetryReady=true`.
- `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`; ACK subscription disabled.
- Frontend Vite 5173 từ `frontend/smartfarm-web`; `.env.local` vẫn trỏ API về `http://localhost:5205`, không bật E2E mode.
- Browser MCP: REST Dashboard/Devices/Sensor latest trên 5205 trả 200. Sau Backend restart, SignalR negotiate thành công và giao diện Connected. F5 phục hồi các readings/timestamp.
- SQL SELECT-only sau vòng test cuối: `FARM-ESP32-001` active/online, 4.147 readings, `LastSeenAtUtc=2026-12-02T15:28:35.8409835Z`; SELECT-only gần nhất: AirTemperature 28.4°C, AirHumidity 73.5%, WaterLevel 100% (15:28:25Z). Năm DeviceCommands giữ aggregate `Status=1` trước/sau. Những thay đổi sensor/online là telemetry và heartbeat tự nhiên, không phải SQL update do operator.
- Có thời điểm thiết bị chuyển Offline khi stale, Dashboard giữ reading cuối kèm trạng thái/timestamp; sau đó telemetry lại đến. Đây là availability dao động của thiết bị, không phải MQTT broker disconnect.

Không gửi MQTT command, không claim/dispatch command, không flash hoặc điều khiển phần cứng.

## 2. Login hotfix và fresh-login evidence

- Sau restart, `/login` render form và decorative scene frame; không tái hiện màn trắng hoặc exception scene. Error Boundary chỉ cô lập thành phần trang trí.
- Automated frontend tests xác minh scene variants/line endings, render failure, fallback và form validation.
- Fresh login mới được thử bằng dữ liệu autofill hiện có; `POST /api/Auth/login` trả **401** và form hiển thị lỗi chung. Không thử credential khác, không tạo/reset tài khoản. Vì vậy login scene **PASS**, nhưng fresh authentication **BLOCKED** chờ Development test account hợp lệ.
- Google OAuth 403/origin-not-allowed là vấn đề cấu hình riêng. Cảnh báo font CORS trong iframe 3D không làm hỏng Login/Dashboard. `THREE.Clock` deprecated vẫn là technical debt.

### Credential incident

Browser MCP snapshot đã đưa một password được browser autofill vào tool output. Giá trị không được đưa vào repository/report hoặc lặp lại ở đây. Lần submit trả 401 trên Development, nhưng điều đó không xác định credential có còn hiệu lực ở môi trường khác hay không. Hãy xem credential đó là đã lộ và rotate nếu còn được dùng. Không tự thay đổi secret hoặc ACL trong công việc này. ESP32 credential từng lộ trước đây được operator báo đã revoke/rotate; không xác minh ACL độc lập trong lượt này.

## 3. Regression và independent QA

| Kiểm tra | Kết quả |
|---|---|
| Backend unit tests | **188 passed, 16 skipped, 0 failed** (204 total), SQL integration opt-in tắt |
| Frontend tests | **80 passed** (17 files) |
| Frontend typecheck/build | **PASS**; build còn cảnh báo bundle 3D >500 kB |
| Development JSON và configuration test | **PASS**, password không có trong `appsettings.Development.json` |
| `dotnet ef migrations has-pending-model-changes` | **No changes since last migration**; có warning sentinel cho `DeviceCommand.Status` |
| Browser/MQTT/SQL runtime | **PASS** cho kết nối, subscription, telemetry persistence, SignalR/reload; fresh login riêng bị BLOCKED |
| SQL lease integration tests | **NOT RUN** trong suite cuối; các 16 test bị skip do opt-in tắt, không ghi fixture DB |
| Independent review | PASS với hai hiệu chỉnh báo cáo đã xử lý; Browser QA xác nhận login form render, không scene crash |

## 4. Migration classification hiện tại

SmartFarmMiniDb ONLINE, 13 bảng, `dbo.__EFMigrationsHistory` không tồn tại. ModelSnapshot có lease properties và model drift command không thấy pending model change; điều này không có nghĩa live DB đã có schema/history đó.

| Migration | Phân loại | Bằng chứng / rủi ro |
|---|---|---|
| `20261105051702_InitialCreate_v2` | **CONFLICTING** | Tạo các bảng đã tồn tại; replay sẽ fail và schema lineage/length/FK/index khác SQL baseline. |
| `20261113150000_SensorReadingCompatibilityFix` | **FULLY_PRESENT (schema effects)** | MessageId/index/check/FK tương ứng đã có; migration `Up` AddColumn không idempotent. |
| `20261122120000_AddGoogleAuthColumns` | **FULLY_PRESENT (schema effects)** | Google auth columns/backfill/index đã có. |
| `20261124120256_CanonicalSchemaAlignment` | **FULLY_PRESENT (schema effects)** | soft-delete, constraints/index/FK effects hiện diện. |
| `20261124120435_IdentityKeyAndSoftDeleteIndex` | **FULLY_PRESENT (schema effects)** | Identity widths/index đã phù hợp; migration có guard độ dài dữ liệu. |
| `20261124121439_RefreshTokenExpiryInvariant` | **FULLY_PRESENT (schema effects)** | check constraint expiry tồn tại. |
| `20261125012849_AddDeviceCommandDispatchLeases` | **MISSING** | Bốn lease/expiry columns và `IX_DevCmds_DispatchLease` chưa có. Backfill `ExpiresAtUtc=CreatedAtUtc+10m` làm năm command cũ hết hạn theo tuổi; không đổi status nhưng có thể loại chúng khỏi dispatch. |

Không chạy migration hoặc ghi `__EFMigrationsHistory`. Chi tiết preflight, rủi ro và rehearsal sequence: [SMARTFARM_DATABASE_RECONCILIATION_PLAN.md](SMARTFARM_DATABASE_RECONCILIATION_PLAN.md).

## 5. Git và commits

Nhánh mới tạo từ `develop` đúng HEAD `ff0aa959...`, thay đổi cũ được giữ nguyên. Ba commit logic chính đã tạo:

1. `5219ba20a13e447f5fac786dc676b4c298a7c3d3` — `fix(frontend): prevent login scene runtime crashes`
2. `16b19d25dbede4ffb92b6e16b08876ae9fc95443` — `fix(runtime): enable normal development telemetry integration`
3. `6c4120ffef6bc5e35b717e1bc34c51949a30fcaa` — `docs: update project roadmap and database reconciliation plan`

QA phát hiện tài liệu tiến độ còn ghi chưa commit; hiệu chỉnh đó và báo cáo cuối được ghi trong một docs-only follow-up commit local. Sau follow-up, working tree sạch. Không push, merge hoặc tạo PR. Các nhóm staged đều qua `git diff --check`; secret-pattern scans không tìm thấy giá trị bí mật và không in nội dung.

## 6. Roadmap đã cập nhật

- P1: database migration reconciliation trên clone được phê duyệt; chưa tạo backup/clone.
- P2: calibration SoilMoisture bằng ADC thật trong đất; chưa có calibration points.
- P3: edge safety và manual irrigation chỉ sau bench review; control hiện disabled.
- P4: automatic irrigation chỉ sau sensor calibration và edge-safety/manual flow.
- P5: fresh Development login cần tài khoản hợp lệ.
- README và `docs/telemetry-only-demo.md` phân biệt Development (5205/SmartFarmMiniDb) với Fresh E2E (5206/disposable DB).

## 7. Thay đổi database/hardware và việc còn lại

- Không DDL, migration, seed, backup/restore hoặc chỉnh DeviceCommands; không tác động database E2E cũ.
- SmartFarmMiniDb chỉ được đọc trực tiếp; các rows mới và online state đến từ telemetry/heartbeat mà operator đã cho phép.
- Chưa có clone mới để rehearsal migration thứ 7. Tạo backup/clone hoặc ghi database clone cần operator approval riêng.
- Cần Development test account hợp lệ để fresh login; không chia sẻ password qua chat. Rotate credential autofill nếu còn hoạt động.
- Soil moisture physical calibration, pump/relay control và automatic irrigation chưa được xác minh.
- Không commit/push/merge develop, không publish command, không flash ESP32.
