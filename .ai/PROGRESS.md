# Smart Farm Mini — Tiến độ dự án

**Cập nhật:** 04/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration` từ `develop` HEAD `ff0aa959c5f0a90f992141301a180cbddb6ced66`. Các thay đổi cũ được giữ nguyên và nội dung đã tách thành các commit local; chưa push.

## Runtime Development

| Hạng mục | Trạng thái | Bằng chứng |
|---|---|---|
| Backend normal Development | PASS | Khởi động bằng `dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http`, không có cờ tạm. `/health/ready`: `SmartFarmMiniDb` Ready, EMQX TLS/8883 Connected, topic chính xác/`GrantedQoS1`, telemetryReady=true, command creation/dispatch=false, ACK subscription=false. Launch profile ghim các cờ an toàn để cấu hình kế thừa không bật lại. |
| MQTT → Backend → SQL | PASS | Hậu kiểm lần khởi động này: readings tăng 8.802→8.811; `FARM-ESP32-001` online và LastSeen cập nhật. 5 commands vẫn Pending, attempts=0, lease trống. |
| Configuration safety hotfix | PASS (source/tests) | `CommandQueue:CommandCreationEnabled` được bind từ section riêng và mặc định false; dispatch mặc định false; ACK filter mặc định rỗng. Backend suite 192 passed, 16 skipped, 0 failed; 5 config binding/launch-profile tests PASS. |
| Frontend normal Development | PASS (HTTP smoke) | Vite đang chạy 5173; GET `/` và `/dashboard` trả 200 với SPA HTML. Không sửa `.env.local`. |
| Dashboard / SignalR sau migration | PASS | Browser MCP Development 04/12/2026: dashboard/API render; `/hubs/sensors/negotiate` 200; SignalR Connected; telemetry thật và timestamp cập nhật. SQL latest AirTemperature 24.00, AirHumidity 71.60, WaterLevel 100.00 khớp dashboard. |
| Fresh login / logout / route protection | PASS | Browser MCP dùng account test operator cung cấp: login mới, session refresh, logout, 9 protected routes redirect về login, re-login PASS. Không lưu password/token. |

## Regression

- Backend full suite: **208/208 PASS**, gồm SQL integration **16/16 PASS** trên disposable fixtures theo kết quả gần nhất của revision hiện tại.
- Re-run ngày 04/12: Backend tiêu chuẩn **192 passed, 16 SQL fixture tests skipped, 0 failed**; Frontend **80/80 passed**, typecheck/build PASS. SQL fixtures không chạy lại để tuân thủ phạm vi chỉ dùng SmartFarmMiniDb; lần opt-in trước trên fixtures có TRX 16/16 PASS.
- Frontend: **80 passed**; typecheck và production build PASS.
- `git diff --check` và JSON cấu hình PASS.
- Browser console: OAuth origin 403/FedCM AbortError, CORS font trong iframe 3D và THREE.Clock deprecation vẫn còn; không chặn email/password login hoặc trang dashboard. Không có uncaught React rendering exception trong acceptance.

## Final PR release gate — 04/12/2026

- SQL fixture regression mới chạy với `SMARTFARM_SQL_LEASE_TESTS=1`: **208/208 PASS, 0 skipped**; trong đó 16 SQL integration tests chạy trên hai LocalDB fixture tên duy nhất `SmartFarmLeaseIT_*`, không dùng `SmartFarmMiniDb` và không kết nối broker MQTT. TRX: `backend/SmartFarm.UnitTests/TestResults/final-sql-integration.trx`.
- Automated Development Acceptance 04/12/2026: **14/14 PASS**, gồm fresh login, dashboard/device/sensor, SignalR/realtime, refresh persistence, logout, 9 protected routes, re-login và command preservation. Xem `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`.
- Operator xác nhận credential autofill bị lộ trước đây đã được đổi; trạng thái **OPERATOR-CONFIRMED**, chưa có kiểm tra độc lập với IdP.
- `origin/develop` fetch xong, vẫn ở `ff0aa959c5f0a90f992141301a180cbddb6ced66`; branch hiện sáu commit ahead, không có thay đổi remote gây conflict. PR chưa push/tạo vì credential/auth gates chưa đạt.

## Database / migration

**Live migration hoàn tất 04/12/2026:** backup COPY_ONLY/CHECKSUM verify PASS; guarded adoption tạo sáu history rows; EF áp dụng duy nhất `20261125012849_AddDeviceCommandDispatchLeases`. Database có 14 user tables, đúng 7 history records, đủ 4 lease/expiry columns và `IX_DevCmds_DispatchLease`; fingerprints nghiệp vụ khớp ngay sau migration. Năm DeviceCommands vẫn Pending, không bị sửa status/payload; đều hết hạn sau backfill. Chi tiết ở `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`.

Ngày 03/12/2026 đã hoàn tất rehearsal riêng: backup `COPY_ONLY/CHECKSUM` được verify; clone `SmartFarmMini_Reconcile_20261203_15a5c6af` có sáu history rows adopted bằng guarded clone-specific procedure và migration #7 chạy qua EF; clean bootstrap `SmartFarmMini_CleanBootstrap_20261203_259acd65` được khởi tạo bằng cả bảy migrations. Clone và clean schema có cùng normalized fingerprint; năm command clone vẫn Pending nhưng đã hết hạn theo backfill `CreatedAtUtc + 10m`. SQL integration: 16/16 PASS trên fixtures riêng. Các clone/test DB và backup được giữ nguyên.

Chi tiết backup, schema differences, QA và live deployment blockers nằm trong `.ai/SMARTFARM_DATABASE_REHEARSAL_REPORT.md`.

## Login hotfix và credential finding — historical snapshot trước acceptance cuối

Ở checkpoint này, scene fallback/error boundary có automated tests và Browser MCP xác nhận `/login` render, nhưng fresh login chưa được thử. Một giá trị autofill đã xuất hiện trong tool output và được xử lý như credential có thể lộ; operator sau đó xác nhận credential đã được đổi. Xác nhận rotation là operator-provided, không được kiểm tra độc lập với IdP. Acceptance mới nhất và trạng thái hiện hành được ghi ở đầu tài liệu và trong `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md`.

## Tiếp theo

1. Thu ADC khô/ẩm trong đất và xác minh calibrated SoilMoisture.
2. Sửa lỗi P2 ở Device Detail đang hiển thị “Chưa có dữ liệu” dù telemetry tồn tại.
3. Sửa nhãn P2 của lệnh lịch sử Pending/hết hạn đang hiển thị “Đang gửi...”.
4. Chỉ sau edge-safety bench review mới xem xét manual irrigation; automatic irrigation là hạng mục sau đó.

Pump/relay control vẫn disabled; automatic irrigation chưa hoạt động. Không có hardware action hay MQTT command nào được thực hiện.
