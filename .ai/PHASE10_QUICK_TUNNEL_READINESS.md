# Phase 10 Release B qua Quick Tunnel

Đã duyệt mở public sau khi toàn bộ CI đạt. Ứng dụng yêu cầu đăng nhập và tắt đăng ký. Dữ liệu cảm biến là lịch sử tổng hợp. SignalR kết nối không xác nhận telemetry vật lý mới.

## Phát hành

- Application SHA: `7f4c71d1719b9b05c6a2fdb5019ada0457acde09`. Manifest Release B: 118 tệp, 0 sai lệch.
- .NET/ASP.NET Core 10.0.16, SDK 10.0.405. Backend và proxy chỉ nghe loopback.
- Database demo: `SmartFarmMini_Phase9_Demo_9C4F18A2`, 13 migrations và 0 device commands theo preflight.
- MQTT, ACK, command creation/dispatch, manual irrigation, camera, registration và Plant Doctor tắt. Tưới tự động DRY-RUN.
- [CI trước khi xử lý ngoại lệ](https://github.com/LEHAu1/Smart-Farm-Mini/actions/runs/49120906877) xác nhận Backend 418 passed, 31 skipped, Frontend và EF PASS. Secret scan báo 5 phát hiện lịch sử. Xem [sổ ngoại lệ](PHASE10_SECRET_REMEDIATION.md).

## Khởi chạy sau khi CI đạt

Kiểm tra cổng 5290/5291 trống. Chạy tunnel trong terminal riêng để có thể dừng ngay:

```powershell
$cf = Join-Path $env:LOCALAPPDATA 'SmartFarmMini\Phase9\tools\cloudflared-2026.12.0-windows-amd64.exe'
& $cf tunnel --url http://127.0.0.1:5290
```

Giữ tunnel chạy và lấy đúng hostname HTTPS vừa được cấp. Chạy từ repo trong terminal thứ hai:

```powershell
.\scripts\phase9-release\Start-Phase9Demo.ps1 -ReleaseSha '7f4c71d1719b9b05c6a2fdb5019ada0457acde09' -DatabaseName 'SmartFarmMini_Phase9_Demo_9C4F18A2' -ReleaseMode B -TrustCloudflareClientIp -PublicOrigin 'https://<hostname>.trycloudflare.com'
```

Xác minh readiness và cờ an toàn trên loopback. Qua hostname public, kiểm tra TLS, đăng nhập/logout, dashboard, thiết bị, lịch sử và CSV, WebSocket, CORS/CSP, limits, quyền sở hữu và denial của endpoint nội bộ. Nếu kiểm tra an toàn thất bại, ngắt tunnel ngay. Chia sẻ thông tin đăng nhập demo qua kênh được duyệt.

## Dừng và khởi động lại

Nhấn Ctrl+C trong terminal cloudflared trước, rồi chạy `.\scripts\phase9-release\Stop-Phase9Demo.ps1`. Xác nhận URL không vào được và listener đã dừng. Khi chạy lại, dùng hostname mới làm exact PublicOrigin. Laptop phải duy trì nguồn và Internet trong phiên demo.

Khi domain `smartfarmmini.id.vn` sẵn sàng, dùng Named Tunnel và route đúng hostname, đặt token ngoài Git, sửa exact PublicOrigin rồi nghiệm thu lại HTTPS và SignalR trước khi chuyển traffic. DNS cần phê duyệt riêng. Xem [runbook Named Tunnel](../scripts/phase9-release/CLOUDFLARE_RUNBOOK.md) và [hồ sơ backup clone](PHASE10_FINAL_DELIVERY_REPORT.md).
