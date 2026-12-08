# Yêu cầu phê duyệt xuất bản Phase 7

**Trạng thái:** CHỜ phê duyệt người vận hành. Chưa push, chưa tạo PR, chưa chạy CI từ xa.

## Đề xuất

- Repository: `LEHAu1/Smart-Farm-Mini`
- Source branch: `integration/deadline-delivery`
- Target branch: `develop`
- Dự kiến: push nhánh bằng fast-forward/non-force push và mở PR draft vào `develop` sau khi operator phê duyệt chính xác HEAD cuối.
- Tested application source baseline: `f2afda4a6621c06f1492e6bcbcd6954a62121000`.
- Candidate trước Phase 7: `238ee84191f05db2a01c7a82bf4688bdbb63e99`; commit đó chỉ bổ sung báo cáo Phase 6. Các thay đổi chuẩn bị Phase 7 là local demo scripts, acceptance documentation và deliverables học thuật; không chỉnh application source.

## Release checks hiện có

- Backend: 332 passed, 27 skipped, 0 failed.
- Frontend: 157/157; typecheck/build PASS.
- SQL migration rehearsal: clone disposable, 12 migrations; không migration lên live database.
- Browser: telemetry, 293-row CSV exact match, Screen Capture upload/gallery/Stop/track ended đã có bằng chứng.
- Secret scan và `git diff --cached --check` phải chạy lại trên staged candidate sau khi xác định chính xác commit cuối; không đưa secrets, database files, backups, Temp logs hay compiler intermediates vào candidate.
- CI trên commit remote cuối chưa chạy.

## Cần operator xác nhận trước xuất bản

1. Phê duyệt push `integration/deadline-delivery` ở đúng HEAD cuối được thông báo sau commit local.
2. Phê duyệt tạo PR draft vào `develop`.
3. Chấp nhận các giới hạn đã công khai: token-specific expiry chưa xác minh, physical ESP32-CAM và soil calibration deferred, actuator control NO-GO, Google OAuth local origin 403, clean demo relaunch bị chặn bởi port đang được tiến trình hiện hữu sử dụng.

Phê duyệt này không cấp quyền merge PR, migration live, flash firmware hay điều khiển relay/bơm.
