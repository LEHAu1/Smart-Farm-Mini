# Smart Farm Mini — Final PR Delivery Report

**Ngày:** 02/12/2026
**Nhánh cần push sau khi được duyệt:** `integration/iot-develop-merge`
**Nguồn:** `feature/iot-end-to-end-integration`
**Đích PR:** `develop`

## Kết quả tích hợp Git

- Merge conflicts trong `appsettings.json` và `appsettings.Development.json` đã được giải quyết.
- Local merge commit: `a4dabdc88487d85ba26c1a32c9cb261774027f5a` — `Merge develop and finalize telemetry-only integration`.
- Commit có parents là feature `7abed64135e6eb680dcacbf65e45d2bb1e549a24` và `origin/develop` `94d4b16353fd7eaaf3e05071207087f984072a62`.
- Có thêm commit tài liệu local để cập nhật báo cáo integration. Không commit nào được push.
- Sau khi hoàn tất báo cáo này, xác minh lại trạng thái sạch, không có `MERGE_HEAD`, không có conflict chưa giải quyết.
- Không thay đổi `develop` hoặc remote branches.

## Cleanup và bảo toàn artifact

- Gỡ khỏi Git tracking đúng **58 generated outputs**: 25 `.trx`, 13 `.diag`, 20 file log/fingerprint `.txt`.
- Dùng `git rm --cached`; xác minh cả 58 bản local vẫn tồn tại.
- Thêm ignore rules giới hạn cho các output `.ai` đã xác định. Không ignore toàn bộ `.ai`.
- Giữ lại source, tests, migrations, launchers, tài liệu Markdown, SQL scripts và MQTT harnesses.
- Không xóa artifact local hoặc file mơ hồ. Danh sách đường dẫn 58 output và nhóm `REVIEW_REQUIRED` nằm trong `.ai/SMARTFARM_FINAL_INTEGRATION_REPORT.md`.
- `.ai/BACKLOG.md` và `.ai/PROGRESS.md` vẫn còn; cả hai có mặt ở hai nhánh và nội dung khớp.
- Rà tĩnh 14 SQL scripts, không chạy script. Các scripts cần giữ nhãn review; một reassignment script có expected reading count cũ. Không dùng các scripts này lên database thật.
- Launcher cũ `.ai/Start_ESP32_Backend_E2E.ps1` vẫn pin database E2E cũ; Fresh E2E launchers được giữ riêng.

## Regression và QA

- Backend: **187 passed, 16 skipped, 0 failed**. 16 SQL integration tests bị skip; không tạo fixture hoặc truy cập database.
- Frontend: **44 tests passed**.
- `npm run typecheck`: PASS.
- `npm run build`: PASS, 2,215 modules; cảnh báo bundle chính **600.81 kB** vượt ngưỡng 500 kB.
- Independent QA xác nhận không còn conflict, 58 artifact local còn nguyên, ignore rules đúng phạm vi, JSON hợp lệ và command safety được giữ.
- `git diff --cached --check`: PASS trước merge commit. Không chạy Browser MCP hoặc HIL trong sprint này.
- Không truy cập production/E2E database, MQTT broker hoặc phần cứng; không chạy migration, publish command hay flash firmware.

## Cấu hình và security

- `appsettings.json` và `appsettings.Development.json` parse JSON hợp lệ.
- Development config không còn `Mqtt.Password`; TLS/8883 bật, ACK filter rỗng, `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`.
- Giữ MQTT backend principal và Fresh E2E launcher pin database `SmartFarmMini_E2E_Fresh_20261126`.
- Scan không in secret: không phát hiện JWT-like hoặc Bearer token trong candidate. Một password heuristic trong test là các DTO fields, không phải MQTT credential.
- Operator xác nhận đã revoke/rotate MQTT principal cũ ngày 02/12/2026. Đây là xác nhận của operator; không tự truy cập EMQX để kiểm chứng. PR diff có thể hiển thị dòng password đã bị xóa khỏi `develop`, nhưng operator báo credential cũ đã không còn hiệu lực.

## Kích thước diff

- Baseline trước cleanup: 200 paths, +34,923 / −467 lines so với merge-base lúc bắt đầu.
- Candidate sau cleanup và gồm cả báo cáo này: **143 paths, +15,056 / −451 lines** so với `origin/develop`.

## PR draft

**Title:** `Harden telemetry-only demo and add calibrated soil moisture support`

**Description:**

> Harden telemetry-only mode and keep command creation/dispatch disabled. Improve MQTT telemetry reliability, device management, Dashboard realtime/offline/sensor display, and add ESP32 soil moisture calibration support. Add Fresh E2E startup scripts and remove hardcoded MQTT credentials from tracked configuration.
>
> Tests: Backend 187 passed, 16 skipped; Frontend 44 passed; typecheck and production build passed. SQL integration tests were skipped. Physical soil-moisture calibration remains pending. The frontend build reports a 600.81 kB main chunk warning.
>
> Pump/relay controls remain disabled. The operator confirmed the previously exposed MQTT credential was revoked/rotated on 2026-12-02; this was not independently verified in EMQX. This PR does not authorize production database migrations or physical actuator operation.

## Trạng thái và hành động còn lại

- `LOCAL_INTEGRATION_COMPLETE`: có, merge commit local đã tạo.
- Push `integration/iot-develop-merge`: PASS, fast-forward/non-force; head đã publish là `c4354440dc4af29052e151167ed30748f047f9cd`.
- PR: [#59](https://github.com/LEHAu1/Smart-Farm-Mini/pull/59), trạng thái OPEN, target `develop`.
- GitHub mergeability: `true`; PR chưa được merge.
- CI run 48: PASS. Cả Backend và Frontend jobs thành công.
- Pull request reviews: chưa có review submission.
- `READY_FOR_PR`: có; branch đã push và PR đã mở.
- `READY_FOR_MERGE`: **BLOCKED pending review**. Cần hoàn tất quy trình review của repository trước khi merge.
- `PR_PUBLICATION_BLOCKED`: không; operator đã xác nhận rotation và đã cho phép push/tạo PR.
- Rotation confirmation là thông tin từ operator, không phải kiểm tra độc lập trên broker. Không ghi password mới vào chat/source/report; giữ secret trong secret store và firmware config bị ignore. Không cấp quyền MQTT command/ACK. Flash firmware cần phê duyệt riêng.
- Không merge trực tiếp vào `develop`; không tự động merge PR.
