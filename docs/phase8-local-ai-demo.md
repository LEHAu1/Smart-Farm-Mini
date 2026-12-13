# Phase 8 — Local Plant Doctor demo guide

## Trạng thái và giới hạn

Đây là bài demo **local, synthetic/disposable**. Plant Doctor chỉ đưa ra gợi ý tham khảo. Đánh giá 12 ảnh Commons cho thấy model đôi khi mô tả chi tiết không có căn cứ; danh sách citation được kiểm tra đúng ID nhưng chưa chứng minh nội dung được nguồn hỗ trợ. Không trình bày là độ chính xác chẩn đoán. Không kết nối relay/bơm, MQTT, `SmartFarmMiniDb`, domain công khai hay Cloudflare Tunnel.

## Thành phần đã kiểm tra

- Backend: .NET SDK 10.0.405; `Microsoft.NETCore.App` và `Microsoft.AspNetCore.App` 10.0.16 từ `D:\Tools\SmartFarmDotNet10_1016`.
- Frontend: Node/NPM và production build theo lockfile của `frontend/smartfarm-web`.
- AI: Ollama 0.40.22 loopback-only, model `qwen3-vl:2b-instruct-q4_K_M`, digest `afc393e3572c07db0bc84aa460d928a16c75f3fbb9ca9e0dccc4fbd2dafb573e`.
- DB acceptance: `SmartFarmMini_Phase8_LocalDemo_20261212_A5EB08FF`, LocalDB; launcher chỉ xác minh danh tính/history và không chạy migration.

## Build và chạy

Mở PowerShell 5.1 tại repository root:

```powershell
.\scripts\phase8-local-demo\Build-Phase8LocalDemo.ps1
.\scripts\phase8-local-demo\Start-Phase8LocalDemo.ps1
```

Mở `http://127.0.0.1:5288`. Launcher kiểm tra model digest, runtime .NET, exact disposable DB, migration history, loopback binding Ollama, API bundle markers và cờ lệnh/actuator tắt. Nếu guard không đạt, dừng và đọc lỗi; không gỡ guard.

Dừng tiến trình do launcher tạo:

```powershell
.\scripts\phase8-local-demo\Stop-Phase8LocalDemo.ps1
```

Không dùng production DB. Không đổi DNS/tunnel. Không đưa file secret hoặc runtime logs lên Git.

## Bằng chứng đã thu được

- Browser MCP: login, Dashboard, profile/camera/snapshot selection, manual scan, history, chat và reload persistence đã chạy trên fixture synthetic/disposable. Gọi `/api/Auth/logout-all` trả 200; SQL sau đó cho thấy 0 refresh session active của tài khoản đó.
- 12 ảnh có giấy phép Commons: quan sát trên các trường hợp đã thử được ghi trong `docs/qa/evidence/phase8-real-image-20261212/README.md`. Grounding **FAIL/NO-GO**; đây không phải benchmark accuracy.
- Thời gian đã đo: cold standalone 183.13 s, warm standalone 9.51 s; warm app có phép đo 3.806 s và lần v9 là 14.016 s. Không có benchmark tải đồng thời hay peak RAM đáng tin cậy.
- Không có external HTTPS/tunnel test; public deployment **BLOCKED** chờ approval riêng, xác minh domain, sanitized demo DB và hoàn tất public security review.
