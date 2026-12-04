# Smart Farm Mini — Tiến độ dự án

**Cập nhật:** 04/12/2026 (Asia/Saigon)
**Nhánh:** `feature/complete-sensor-integration`, baseline `develop` HEAD `3792fe72cf33435346dcb88b5249922576d1012a`.

## Sprint 3A runtime recovery — 04/12/2026

- **Windows/LocalDB:** PASS. Windows host access hoạt động; LocalDB `MSSQLLocalDB`, database `SmartFarmMiniDb`; bảy migration IDs hiện diện. Chỉ đọc, không chạy migration.
- **Backend regression:** PASS: 192 passed, 16 opt-in SQL fixture tests skipped, 0 failed qua `dotnet test --no-build --no-restore`. Lần build/test có build bị file lock do WebAPI đang dùng output assemblies; service không bị dừng.
- **Frontend regression:** latest Sprint 3A **100/100 PASS**, focused Device Detail **11/11 PASS**, typecheck/build PASS. Backend historical full run **208/208 PASS**; lần mới nhất là no-build 192 passed / 16 skipped.
- **Device Detail và commands:** runtime PASS. FARM-ESP32-001 reconnect; SQL/API/UI cho thấy dữ liệu mới và online, Dashboard/Device Detail cập nhật không refresh rồi giữ dữ liệu khi reload. Năm command cũ vẫn Pending nhưng hết hạn, attempts=0, lease trống; không sửa hay dispatch.
- **Health:** PASS khi đọc lại: DB Ready, MQTT Connected, telemetry `GrantedQoS1`, telemetryReady=true; command creation/dispatch và ACK subscription đều false. Backend 5205, Frontend 5173 đang chạy.
- **Browser/auth:** Device Detail, command history, SignalR và refresh được xác minh bằng Browser MCP trong phiên. Fresh login do operator xác nhận; logout/protected-route được bảo đảm bởi acceptance 14/14 đã ghi trước đó. Chrome trust bridge không khả dụng khi thử lặp logout cuối phiên.
- **Sprint verdict:** `SPRINT_3A_SOFTWARE_COMPLETE: YES`; `SPRINT_3A_READY_FOR_PR: YES` cho phạm vi software-only. `SPRINT_3B_PHYSICAL_CALIBRATION: DEFERRED`; không có ADC soil endpoints thực nghiệm. `MONITORING_MVP_COMPLETE: NO`; `ACTUATOR_CONTROL: NO-GO`.
- **QA/incident:** independent QA PASS cho source/test review; không tuyên bố subagent tái chạy runtime/SQL. MQTT credential exposure cũ vẫn là rủi ro; operator đã báo revoke/rotate nhưng chưa xác minh độc lập với broker/IdP.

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
- Re-run ngày 04/12 trước Sprint 3A: Backend tiêu chuẩn **192 passed, 16 SQL fixture tests skipped, 0 failed**; Frontend lúc đó **80/80 passed**, typecheck/build PASS. Đây là snapshot cũ; latest Sprint 3A Frontend là **100/100**.
- Frontend latest Sprint 3A: **100/100 passed**; Device Detail focused tests **11/11 PASS**; typecheck và production build PASS.
- `git diff --check` và JSON cấu hình PASS.
- Browser console: OAuth origin 403/FedCM AbortError, CORS font trong iframe 3D và THREE.Clock deprecation vẫn còn; không chặn email/password login hoặc trang dashboard. Không có uncaught React rendering exception trong acceptance.

## Historical Development PR release gate — 04/12/2026 (superseded)

Đây là checkpoint trước khi hoàn tất Sprint 3A; trạng thái test/runtime/PR ở đây không còn là trạng thái hiện hành.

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

1. Thu tối thiểu 30 mẫu ADC trong đất khô và 30 mẫu trong đất ẩm có kiểm soát; người vận hành hiện chưa thể lấy mẫu.
2. Thực hiện Browser MCP acceptance khi bridge trình duyệt khả dụng.
3. Chỉ sau edge-safety bench review mới xem xét manual irrigation; automatic irrigation là hạng mục sau đó.

Pump/relay control vẫn disabled; automatic irrigation chưa hoạt động. Không có hardware action hay MQTT command nào được thực hiện.

## Historical Sprint 3 checkpoint before runtime recovery — 04/12/2026 (superseded)

- Device Detail đã gọi latest readings cho đúng device ID thuộc tài khoản, chặn response/API và SignalR có device ID khác, hiển thị temperature/humidity/water level, calibration-aware soil, unsupported water temperature, timestamp, online/offline, stale, empty và error state. Unit tests: 10/10 PASS; live SQL/API comparison và Browser runtime chưa được xác minh trong lượt này.
- Trang Commands phân biệt Pending còn hạn (`Chờ xử lý`) và Pending hết hạn (`Đã hết hạn`) bằng `ExpiresAtUtc`; ranh giới là `now >= expiry` theo UTC. Attempt count/lease không được coi là bằng chứng publish; ACK giữ nhãn riêng, không đồng nghĩa đã chạy bơm. Frontend command tests: 11/11 PASS.
- Backend đã có SoilMoisture 0–100 validation, persistence, deduplication, latest/history và SignalR; không cần code/schema change. EF sentinel warning là DB default Pending=1 so với CLR enum sentinel 0; constructor đặt Pending rõ ràng.
- Firmware build-only: PASS với ESP32 DevKit; RAM 47,088 bytes (14.4%), Flash 913,885 bytes (69.7%). Firmware helper dùng ADC 12-bit GPIO34, trung bình 8 mẫu, hỗ trợ cả polarity và không publish SoilMoisture khi calibration thiếu/sai. Không flash.
- Soil calibration vật lý: BLOCKED vì operator chưa thể lấy mẫu; chưa có endpoint thực nghiệm và không có SoilMoisture calibrated telemetry.
- QA độc lập: Frontend 99/99, typecheck và production build PASS; Vite còn cảnh báo chunk >500 kB. Browser MCP BLOCKED do in-app bridge không được trust. Backend code không thay đổi; test rerun bị môi trường/testhost chặn; evidence suite trước đó 208/208 vẫn là baseline.
