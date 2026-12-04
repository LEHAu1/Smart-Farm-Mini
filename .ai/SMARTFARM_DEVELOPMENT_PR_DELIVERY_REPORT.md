# Smart Farm Mini — Development PR Delivery Report

**Ngày:** 04/12/2026 (Asia/Saigon)
**Repository:** `LEHAu1/Smart-Farm-Mini`
**Branch:** `feature/development-runtime-integration` → `develop`

## 1. Tài liệu đã đối soát

- `.ai/SMARTFARM_DEVELOPMENT_ACCEPTANCE_TEST_REPORT.md` ghi acceptance mới nhất: 14/14 PASS.
- `.ai/SMARTFARM_FINAL_CONFIGURATION_HOTFIX_REPORT.md`, `.ai/SMARTFARM_LIVE_DATABASE_MIGRATION_REPORT.md`, `.ai/PROGRESS.md` và `.ai/BACKLOG.md` giữ snapshot blocker cũ dưới nhãn historical, đồng thời đặt Browser acceptance mới và trạng thái hiện hành ở phần mới nhất.
- Các failure trước đây không bị xóa: Browser bridge/login trước acceptance, credential chưa xác nhận tại checkpoint cũ, OAuth origin 403 và các UI/firmware technical debt vẫn được ghi nhận theo thời điểm.
- Credential autofill rotation được phân loại **operator-confirmed**, chưa independently verified với IdP.
- Backend standard rerun gần nhất: 192 pass, 16 opt-in SQL tests skip, 0 fail. Full opt-in run trước đó trên cùng application revision: 208/208 pass, gồm SQL 16/16 trên disposable fixtures. Frontend mới rerun: 80/80 pass, typecheck/build pass.

## 2. Git và source revision

- Application HEAD có kiểm thử: `a7a1cc97f3534e75510246d7e054ad8fa9c80ace`.
- Commit acceptance/docs: `71758c949c50e459d200bb58ded59dccdf1fd6db` (`docs: finalize development acceptance and release readiness`).
- Publication metadata commit: `c450cd9f8e713afafdf233bb9cc69982beb73e8c` (`docs: record development PR publication status`).
- PR verification head before final report updates: `5dc59a686a1caf9ec855d72e12d3d1ec52d1c3b2`; the subsequent report-refresh head was `a919024cee1a7b991b9bcb28c2ce7b462d62d045`.
- Sau `git fetch origin develop`, `origin/develop` là `ff0aa959c5f0a90f992141301a180cbddb6ced66`; branch feature tại checkpoint `a919024` ahead 10, behind 0.
- Các lần push thành công bằng fast-forward, không force; không rewrite lịch sử.
- PR diff tại verification head: 32 files, +1,493/−194. Không có application source thay đổi sau acceptance; các commit sau acceptance chỉ cập nhật tài liệu.
- Không có application source diff ngoài HEAD sau acceptance. Working tree có các tài liệu nghiệm thu/release gate; không có source, migration, DB, User Secrets, TRX hay generated application artifacts mới.
- `git diff --check` và whitespace scan trên báo cáo cập nhật: PASS.
- Secret-pattern scan trên branch diff lúc pre-publication: 0 finding; scanner kiểm tra assignment-like secret, JWT, private-key, credential URL, AWS/GitHub token patterns. Đây là scan pattern, không thay thế secret-management verification.
- Commit tài liệu final acceptance theo yêu cầu được tạo trước khi push; SHA sẽ được ghi trong publication addendum.

## 3. PR publication

**Trạng thái:** PR đã publish, đang mở; không merge tự động.

- Base: `develop`
- Head: `feature/development-runtime-integration`
- Title: **Stabilize Development runtime and enforce telemetry-only safety**
- PR: [#61](https://github.com/LEHAu1/Smart-Farm-Mini/pull/61)
- PR head/base tại CI gần nhất: `a919024cee1a7b991b9bcb28c2ce7b462d62d045` → `develop` (`ff0aa959c5f0a90f992141301a180cbddb6ced66`).
- PR đang `open`, `mergeable=true`, chưa merged.

PR description dự kiến:

> - Prevent login-scene runtime failures with a scene boundary and fallback.
> - Integrate normal Development MQTT over EMQX TLS and persist real telemetry.
> - Record the verified seven-migration reconciliation and local adoption.
> - Bind command creation through `CommandQueue` and fail closed by default for command creation, dispatch and ACK subscription.
> - Backend regression: full opt-in suite 208/208 PASS (including 16 SQL integration tests); latest standard rerun 192 passed, 16 opt-in tests skipped, 0 failed.
> - Frontend regression: 80/80 PASS; typecheck and production build PASS.
> - Development Browser Acceptance: 14/14 PASS, including fresh login, logout, route protection, re-login, telemetry/SignalR and persistence.
> - Remaining technical debt: Device Detail reading state, stale command labels, Google OAuth origin, scene font CORS, `THREE.Clock` deprecation, bundle size and physical soil calibration.
> - Pump/relay and automatic irrigation remain disabled; physical control is NO-GO.

### CI và review status

- GitHub Actions CI run **#53** (`47302127042`) trên acceptance commit `71758c949c50e459d200bb58ded59dccdf1fd6db`: **success**.
- Sau docs-only publication metadata commit, CI run **#54** (`47302685390`) trên PR head `c450cd9f8e713afafdf233bb9cc69982beb73e8c`: **success**. Frontend job và Backend job đều completed/success; build, tests và upload evidence steps successful.
- CI run **#55** (`47303090640`) trên PR head `5dc59a686a1caf9ec855d72e12d3d1ec52d1c3b2`: **success**.
- CI run **#56** (`47303445899`) trên report-refresh PR head `a919024cee1a7b991b9bcb28c2ce7b462d62d045`: **success**. Backend và Frontend jobs, build/test steps đều completed/success.
- GitHub combined status endpoint trả không có legacy status contexts; workflow-jobs endpoint xác nhận hai jobs success.
- PR hiện chưa có reviewer được request hoặc review submission.
- Đọc branch-protection endpoint bị GitHub integration từ chối HTTP 403; do đó required review/check policy của `develop` **NOT VERIFIED**. Không suy diễn rằng không có yêu cầu bảo vệ.
- CI run #56 xanh trên PR head trước bản ghi delivery cuối này; các thay đổi kế tiếp chỉ là tài liệu, không đổi source ứng dụng. Branch-protection/review policy vẫn chưa thể xác minh do quyền đọc endpoint bị từ chối.

## 4. Remaining technical debt and next sprint

1. Device Detail does not show available latest telemetry.
2. Expired historical commands are shown as “Đang gửi...”.
3. Collect real dry/soil-moist calibration samples for SoilMoisture.
4. Review EF `DeviceCommand.Status` sentinel/default behavior before actuator work.
5. Configure Google OAuth allowed origins for local Development.
6. Resolve scene iframe font CORS and replace deprecated `THREE.Clock` usage.
7. Split/optimize oversized frontend scene chunks.

Next sprint should start with the two UI state defects, then soil calibration; keep command creation/dispatch disabled until a separate edge-safety review and authorization.

## 5. Current verdict before publication

| Verdict | Status |
|---|---|
| DEVELOPMENT_FINALIZED | **PASS** — telemetry-only scope |
| PR_PUBLICATION | **PASS** — PR #61 đã mở, push không force, CI run #56 success |
| READY_FOR_MERGE | **PENDING** — cần review; branch protection/required review policy không truy cập được qua integration |
| ACTUATOR_CONTROL | **NO-GO** |
