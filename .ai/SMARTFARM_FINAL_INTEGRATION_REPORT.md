# Smart Farm Mini — Final Integration Sprint

**Ngày:** 02/12/2026
**Nhánh nguồn:** `feature/iot-end-to-end-integration`
**Nhánh tích hợp local:** `integration/iot-develop-merge`
**Đích:** `origin/develop`

## 1. Git status và nhánh tích hợp

- Đã fetch `origin`; refs sau fetch: `origin/develop` = `94d4b16`, feature = `7abed64`.
- Tạo `integration/iot-develop-merge` từ feature và chạy `git merge --no-commit --no-ff origin/develop`.
- Merge đã hoàn tất bằng local merge commit `a4dabdc88487d85ba26c1a32c9cb261774027f5a` với message `Merge develop and finalize telemetry-only integration`.
- Parents của merge commit là feature `7abed64135e6eb680dcacbf65e45d2bb1e549a24` và `origin/develop` `94d4b16353fd7eaaf3e05071207087f984072a62`.
- `MERGE_HEAD` đã đóng, không còn conflict. Thay đổi gồm cấu hình, `.gitignore`, báo cáo này và 58 generated outputs được gỡ khỏi Git tracking.
- Baseline trước cleanup so với merge-base khi bắt đầu sprint (`626ba15138e543913ce3a8c3d84ff4d09b470d5f`): 200 paths, 34,923 insertions và 467 deletions.
- Candidate staged so với cùng merge-base: 144 paths, 14,997 insertions và 467 deletions (giảm 56 paths, giảm 19,926 insertions).
- Diff cuối từ `origin/develop` tới nhánh integration: 142 paths, 14,986 insertions và 451 deletions.
- Merge commit local đã tạo; chưa push và chưa tạo PR.
- Working tree sạch sau các local commits; nhánh integration chưa có upstream push mới.
- Không có thao tác nào thay đổi `develop` hoặc remote branch. Không truy cập database, MQTT broker hay phần cứng.

## 2. Giải quyết conflict

Hai conflict ban đầu:

- `backend/SmartFarm.WebAPI/appsettings.json`: chọn cấu hình feature; hai nhánh có cùng giá trị cấu hình hiệu lực.
- `backend/SmartFarm.WebAPI/appsettings.Development.json`: giữ cấu hình feature để không mang MQTT password từ `develop`; thêm `Mqtt.ClientId = SmartFarm-WebAPI` từ `develop`. Giá trị này khớp mặc định trong `MqttBrokerSettings`.

Kiểm tra candidate sau khi resolve:

- Cả hai file parse JSON thành công.
- `Mqtt.Password` không có trong Development config.
- TLS bật, port 8883; `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`.
- Host, username và telemetry filter giữ theo cấu hình feature. ACK filter vẫn trống.
- Connection string Development được giữ theo feature; Fresh E2E launcher ghi đè và pin tới `SmartFarmMini_E2E_Fresh_20261126`. Launcher không được chạy trong sprint này.
- Không chạy migration.

## 3. Backend regression

**PASS — xác minh độc lập:**

- Lệnh: `dotnet test backend/SmartFarm.UnitTests/SmartFarm.UnitTests.csproj --no-restore`
- Kết quả: **187 passed, 16 skipped, 0 failed; 203 total**.
- 16 test SQL integration bị skip; không kết nối SQL Server/database.
- Rà cấu hình xác nhận Fresh E2E launcher đặt connection string riêng, command creation/dispatch false và ACK subscription disabled; MQTT secret được lấy từ runtime configuration, không in giá trị.
- Không chạy WebAPI, MQTT harness hoặc migration.

## 4. Frontend regression

**PASS — xác minh độc lập:**

- `npm run test`: **13 files, 44 tests passed**.
- `npm run typecheck`: PASS.
- `npm run build`: PASS; Vite transform 2,215 modules.
- Build có cảnh báo main JavaScript chunk **600.81 kB**, vượt ngưỡng cảnh báo 500 kB. Đây không làm build thất bại.
- Rà source: E2E mode đòi API URL được cấu hình rõ; controls đóng mặc định khi `VITE_CONTROL_DISABLED=true`; SignalR không giả lập trạng thái Negotiating; Dashboard có nhãn nhị phân WaterLevel và phân biệt dữ liệu SoilMoisture.
- Không chạy trình duyệt/Browser MCP trong sprint này.

## 5. Artifact cleanup

Đã dùng `git rm --cached` cho đúng 58 file generated bên dưới. Cả 58 file vẫn còn trên đĩa local; không xóa nội dung local. `.gitignore` đã được cập nhật bằng các pattern có phạm vi `.ai` cụ thể; không ignore toàn bộ thư mục `.ai`.

### Đã gỡ tracking — 25 file TRX

- `.ai/e2e-ownership-sql-qa-20261126/ownership-sql.trx`
- `.ai/e2e-test-results/emqx-e2e-final.trx`
- `.ai/emqx-test-results/emqx-backend-telemetry-only-final.trx`
- `.ai/emqx-test-results/emqx-backend-telemetry-only.trx`
- `.ai/firmware-readiness-qa-results/firmware-readiness-handler-qa.trx`
- `.ai/firmware-readiness-qa-results/firmware-readiness-telemetry-sql-qa-rerun.trx`
- `.ai/firmware-readiness-qa-results/firmware-readiness-telemetry-sql-qa.trx`
- `.ai/mqtt-reliability-trx/mqtt-command-focused.trx`
- `.ai/mqtt-reliability-trx/mqtt-reliability-coordinator.trx`
- `.ai/mqtt-reliability-trx/mqtt-reliability-full.trx`
- `.ai/mqtt-reliability-trx/mqtt-reliability-independent.trx`
- `.ai/mqtt-telemetry-sql-results/mqtt-telemetry-sql-reliability.trx`
- `.ai/phase2-lease-test-results/phase2-lease-integration-final.trx`
- `.ai/phase2-lease-test-results/phase2-lease-integration-fixture.trx`
- `.ai/phase2-lease-test-results/phase2-lease-integration.trx`
- `.ai/phase2-lease-test-results/phase2-lease-optout.trx`
- `.ai/phase2-qa-results/phase2-backend-after-fix.trx`
- `.ai/phase2-qa-results/phase2-backend-dashboard-regressions.trx`
- `.ai/phase2-qa-results/phase2-backend-final-independent-qa.trx`
- `.ai/phase2-qa-results/phase2-backend-independent-qa.trx`
- `.ai/phase2-qa-results/phase2-backend-postfix-independent-qa.trx`
- `.ai/phase2-qa-results/phase2-lease-independent-optout.trx`
- `.ai/phase2-qa-results/phase2-lease-independent-qa.trx`
- `.ai/phase2-qa-results/post-readiness-qa.trx`
- `.ai/phase2-qa-results/qa-e2e-regression-rerun.trx`

### Đã gỡ tracking — 13 VSTest diagnostic files

- `.ai/mqtt-command-focused.diag`
- `.ai/mqtt-command-focused.host.26-11-25_08-48-58_97434_5.diag`
- `.ai/mqtt-reliability-coordinator.diag`
- `.ai/mqtt-reliability-coordinator.host.26-11-25_08-44-26_41119_5.diag`
- `.ai/mqtt-reliability-full.diag`
- `.ai/mqtt-reliability-full.host.26-11-25_08-48-38_92496_5.diag`
- `.ai/mqtt-reliability-vstest.diag`
- `.ai/mqtt-reliability-vstest.host.26-11-25_08-43-59_62630_5.diag`
- `.ai/phase2-lease-test-vstest.diag`
- `.ai/phase2-lease-test-vstest.host.26-11-25_10-22-52_68806_5.diag`
- `.ai/phase2-lease-vstest-fixture.diag`
- `.ai/phase2-lease-vstest-fixture.host.26-11-25_10-25-13_76748_5.diag`
- `.ai/phase2-lease-vstest-fixture.host.26-11-25_10-25-27_12339_5.diag`

### Đã gỡ tracking — 20 output/fingerprint text files

- `.ai/DeploymentPrep_Rehearsal_Apply.txt`
- `.ai/DeploymentPrep_Rehearsal_DryRun.txt`
- `.ai/DeploymentPrep_Rehearsal_Rerun.txt`
- `.ai/DeploymentPrep_StableGuard_DryRun.txt`
- `.ai/Fingerprint_SmartFarmMini_QA_Bootstrap_20261124_6A91.txt`
- `.ai/Fingerprint_SmartFarmMini_QA_Reconcile_20261124_B72F.txt`
- `.ai/Phase2_Rehearsal_SchemaFingerprint.txt`
- `.ai/QA_Adoption_Apply.txt`
- `.ai/QA_Adoption_DryRun.txt`
- `.ai/QA_Adoption_DryRun_Revised.txt`
- `.ai/QA_Deployment_Rehearsal_Fingerprint.txt`
- `.ai/QA_Final_Fingerprint.txt`
- `.ai/QA_IdentityGuard_Failure.txt`
- `.ai/QA_Live_Fingerprint.txt`
- `.ai/e2e-ownership-sql-qa-20261126/database-identity.txt`
- `.ai/postreadiness-adoption-apply-result.txt`
- `.ai/postreadiness-adoption-dryrun.txt`
- `.ai/postreadiness-before-lease-update.txt`
- `.ai/postreadiness-migration-preflight.txt`
- `.ai/postreadiness-postmigration.txt`

### Giữ lại — REVIEW_REQUIRED

- **14 SQL scripts**: `.ai/E2E_DEVICE_REASSIGNMENT_CLONE_FORWARD_DO_NOT_EXECUTE.sql`, `.ai/E2E_DEVICE_REASSIGNMENT_CLONE_REVERSE_DO_NOT_EXECUTE.sql`, `.ai/E2E_DEVICE_REASSIGNMENT_DO_NOT_EXECUTE.sql`, `.ai/E2E_DEVICE_REASSIGNMENT_REVERSE_DO_NOT_EXECUTE.sql`, `.ai/Phase2_Rehearsal_Adoption_Apply.sql`, `.ai/Phase2_Rehearsal_Adoption_DryRun.sql`, `.ai/Phase2_Rehearsal_HistorySchema.sql`, `.ai/Phase2_Rehearsal_Postflight.sql`, `.ai/SchemaFingerprint.sql`, `.ai/e2e-reassignment-rehearsal-20261126/01_backup.sql`, `.ai/e2e-reassignment-rehearsal-20261126/02_verify_and_filelist.sql`, `.ai/e2e-reassignment-rehearsal-20261126/03_restore_clone.sql`, `.ai/e2e-reassignment-rehearsal-20261126/04_clone_identity.sql`, `.ai/postreadiness-adoption-apply.sql`. These contain database procedures/metadata and must not be removed or published without review.
- **Audit/rehearsal reports**: `.ai/DEVICE_OWNERSHIP_TRANSFER_REPORT.md`, `.ai/DEVICE_REGISTRATION_BUGS.md`, `.ai/DEVICE_REGISTRATION_FIX_SUMMARY.md`, `.ai/DEVICE_REGISTRATION_TEST_REPORT.md`, `.ai/E2E_DEVICE_REASSIGNMENT_PLAN.md`, `.ai/EF_MIGRATION_DEPLOYMENT_READINESS.md`, `.ai/EF_MIGRATION_FINALIZATION_REPORT.md`, `.ai/EF_MIGRATION_RECONCILIATION_REPORT.md`, `.ai/EMQX_BACKEND_INTEGRATION_REPORT.md`, `.ai/EMQX_TELEMETRY_E2E_REPORT.md`, `.ai/ESP32_BACKEND_E2E_READINESS_REPORT.md`, `.ai/ESP32_CLOUD_PREFLASH_REPORT.md`, `.ai/ESP32_FINAL_PREFLASH_QA_REPORT.md`, `.ai/FIRMWARE_EMQX_READINESS_REPORT.md`, `.ai/FRESH_ESP32_E2E_REPORT.md`, `.ai/FUNCTIONAL_COVERAGE_MATRIX.md`, `.ai/INTEGRATION_READINESS_PHASE2_REPORT.md`, `.ai/LOCAL_INTEGRATION_TEST_REPORT.md`, `.ai/MQTT_COMMAND_QUEUE_SAFETY_REPORT.md`, `.ai/MQTT_COMMAND_RELIABILITY_REPORT.md`, `.ai/MQTT_DISPATCHER_INTEGRATION_TEST_REPORT.md`, `.ai/SMARTFARM_DEMO_FINISHING_REPORT.md`, `.ai/SMARTFARM_DEMO_REMEDIATION_REPORT.md`, `.ai/SMARTFARM_FRESH_E2E_RUNTIME_RECOVERY.md`, `.ai/SMARTFARM_HIL_E2E_QA_REPORT.md`, `.ai/SMARTFARM_MQTT_POST_ROTATION_REPORT.md`, `.ai/SMARTFARM_MQTT_SECURITY_HOLD_PLAN.md`, `.ai/SMARTFARM_POST_E2E_READINESS_REPORT.md`, `.ai/SMARTFARM_POST_REMEDIATION_RUNTIME_REPORT.md`, `.ai/SMARTFARM_SPRINT2_SOILMOISTURE_REPORT.md`. Review for relevance, sensitive operational data, and history value.
- **Harness/launcher sources**: `.ai/.emqx-canonical-sub-harness/Harness.csproj`, `.ai/.emqx-canonical-sub-harness/Program.cs`, `.ai/.emqx-sub-qa/Program.cs`, `.ai/.emqx-sub-qa/Qa.csproj`, `.ai/emqx-subscription-harness/EmqxSubscriptionHarness.csproj`, `.ai/emqx-subscription-harness/Program.cs`, `.ai/emqx-telemetry-publisher/Program.cs`, `.ai/emqx-telemetry-publisher/TelemetryPublisher.csproj`. Review before inclusion because these are test utilities.
- `.ai/Start_ESP32_Backend_E2E.ps1` pins the prior E2E database; review whether it should be excluded. Keep the Fresh E2E launchers after secret-safe review.
- `.ai/BACKLOG.md` và `.ai/PROGRESS.md` đều tồn tại trong `HEAD` và `origin/develop`; nội dung hiện tại bằng nhau giữa hai nhánh. Chúng không bị xóa, không cần phục hồi.
- SQL review: 14 scripts được đọc tĩnh, không chạy. Script reassignment có `DB_NAME()` guard đúng database E2E riêng, target owner mặc định NULL, transaction/rollback và kiểm tra số dòng. Nhắc đến `SmartFarmMiniDb` trong comment cấm trỏ script tới DB đó. Một số expected reading counts đã cũ; không được chạy nếu chưa có preflight mới và phê duyệt riêng. Các script migration-adoption/restore chỉ được giữ để review, không chạy trong sprint.
- `.ai/emqx-telemetry-publisher/Program.cs` là publisher utility; không chạy. Launcher cũ trỏ database E2E cũ và không được dùng cho Fresh E2E.

`.gitignore` additions applied: `.ai/**/*.trx`, `.ai/**/*.diag`, `.ai/**/database-identity.txt`, `.ai/**/*Fingerprint*.txt`, `.ai/**/postreadiness-*.txt`, `.ai/DeploymentPrep_*.txt`, `.ai/QA_Adoption_*.txt`, `.ai/QA_IdentityGuard_Failure.txt`. Các pattern không ignore toàn bộ `.ai`; source, SQL, launchers và Markdown vẫn được theo dõi.

## 6. Security findings

- `origin/develop` contains a non-empty MQTT password in tracked Development configuration. The value is intentionally not reproduced here.
- Candidate Development configuration has no `Mqtt.Password` property. A non-printing scan across 200 changed paths found zero JWT-like strings and zero Bearer tokens. One password-assignment heuristic match was test DTO fields (`CurrentPassword`, `NewPassword`, `ConfirmNewPassword`) in `BackendEndpointsTests.cs`, not MQTT credentials.
- Operator has **not confirmed** rotation/revocation of the exposed MQTT principal. This is an unresolved security risk and blocks publication of the PR. A PR diff may surface the removed line from the target branch to reviewers; do not publish while rotation remains unconfirmed.
- Backend and firmware MQTT principals remain distinct in configuration. No MQTT connection/publish was attempted.
- PR diff dự kiến sẽ hiển thị việc xóa dòng password đang nằm trong `origin/develop`. Vì chưa xác nhận principal cũ bị revoke, không publish diff này; cleanup source không thay thế rotation.
- Hướng dẫn operator rotation trong EMQX Cloud Console: mở deployment → Access Control → Authentication/Users; revoke/disable principal cũ hoặc rotate secret; tạo/cập nhật principal ESP32 riêng với Publish đúng telemetry topic và không cấp command/ACK quyền; giữ Backend principal riêng. Cập nhật mật khẩu mới chỉ trong local User Secrets/ignored firmware config, không dán vào chat, source hoặc report. Sau đó xác nhận revocation; việc flash firmware cần phiên phê duyệt riêng.

## 7. PR title and draft description

**Title:** `Harden telemetry-only demo and add calibrated soil moisture support`

**Description:**

> Harden telemetry-only mode and keep command creation/dispatch disabled. Improve MQTT telemetry reliability, device management, Dashboard realtime/offline/sensor display, and add ESP32 soil moisture calibration support. Add Fresh E2E startup scripts and remove hardcoded MQTT credentials from tracked configuration.
>
> Tests: Backend 187 passed, 16 skipped; Frontend 44 passed; typecheck and production build passed. JSON configuration validation passed. SQL integration tests were skipped, and physical soil-moisture calibration remains pending. The frontend build reports a 600.81 kB main chunk warning.
>
> Pump/relay controls remain disabled. The exposed MQTT credential has not been confirmed revoked. This PR does not authorize production database migrations or physical actuator operation.

## 8. Remaining blockers and approvals

- Confirm rotation/revocation before PR publication.
- Review the listed `.ai` reports, SQL scripts, and harnesses before PR inclusion. The 58 generated files were removed from Git tracking with local copies preserved.
- Local merge commit đã tạo theo ủy quyền. Push, PR creation và mọi artifact removal bổ sung vẫn cần phê duyệt riêng.
- SQL integration was not run because no disposable fixture was created/approved in this sprint. Browser MCP and physical soil calibration were not run.

## 9. Verdict

**LOCAL_INTEGRATION_COMPLETE** sau khi merge commit được tạo. **READY_FOR_PR: NO, pending operator review. PR_PUBLICATION_BLOCKED** đến khi rotation/revocation được xác nhận và các file `REVIEW_REQUIRED` được quyết định. Không publish diff có thể hiển thị credential cũ chưa được xác nhận revoke.
