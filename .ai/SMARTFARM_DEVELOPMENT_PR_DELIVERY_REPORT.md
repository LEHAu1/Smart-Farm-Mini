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

- Application HEAD trước commit tài liệu: `a7a1cc97f3534e75510246d7e054ad8fa9c80ace`.
- Sau `git fetch origin develop`, `origin/develop` là `ff0aa959c5f0a90f992141301a180cbddb6ced66`; branch feature ahead 6, behind 0.
- Không có application source diff ngoài HEAD sau acceptance. Working tree có các tài liệu nghiệm thu/release gate; không có source, migration, DB, User Secrets, TRX hay generated application artifacts mới.
- `git diff --check` và whitespace scan trên báo cáo cập nhật: PASS.
- Secret-pattern scan trên branch diff lúc pre-publication: 0 finding; scanner kiểm tra assignment-like secret, JWT, private-key, credential URL, AWS/GitHub token patterns. Đây là scan pattern, không thay thế secret-management verification.
- Commit tài liệu final acceptance theo yêu cầu được tạo trước khi push; SHA sẽ được ghi trong publication addendum.

## 3. PR publication

**Trạng thái:** đang chờ hoàn tất commit/push và kiểm tra PR. Không merge tự động.

- Base: `develop`
- Head: `feature/development-runtime-integration`
- Title: **Stabilize Development runtime and enforce telemetry-only safety**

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

PR number/URL, final remote commit, CI, mergeability and required reviews will be added after publication; no remote PR status is claimed yet.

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
| PR_PUBLICATION | **PENDING** — documentation commit, push, PR and CI checks not yet complete |
| READY_FOR_MERGE | **PENDING** — requires PR CI and review evidence |
| ACTUATOR_CONTROL | **NO-GO** |
