# Phase 9 — báo cáo nghiệm thu Release B và trạng thái public demo

**Ngày:** 12/12/2026 (Asia/Ho_Chi_Minh)

**Nhánh:** `codex/phase9-release-hardening`

**Mã nguồn đã chạy:** `10d685c6acc1e76dee8dc923fa8c0c608bff27f4`

**Database:** `SmartFarmMini_Phase9_Demo_6C12A4F9` (LocalDB riêng, dữ liệu tổng hợp)

**Giới hạn:** Không public, không thay DNS/tunnel, không truy cập database thật, MQTT broker, firmware hoặc actuator.

## Kết quả tổng hợp

| Cổng nghiệm thu | Kết quả | Bằng chứng/phạm vi |
|---|---|---|
| Source readiness | **PASS cục bộ** | Nhánh Phase 9 có 4 commit sau Phase 8; working tree không có thay đổi tracked trước commit tài liệu này. Commit security `81cfde6` là tổ tiên của HEAD. |
| SDK/runtime | **PASS** | SDK `10.0.405` tại `D:\Tools\SmartFarmDotNet10_1016\dotnet.exe`; chữ ký Authenticode hợp lệ, signer Microsoft Corporation (.NET). Runtime trong tiến trình Backend đã nạp từ `D:\Tools\SmartFarmDotNet10_1016\shared\Microsoft.NETCore.App\10.0.16`. ASP.NET Core và .NET runtime 10.0.16 có mặt trong cài đặt cô lập. |
| Dependency advisory | **PASS trong lần kiểm tra hiện tại** | `dotnet list backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj package --vulnerable --include-transitive`: không có package dễ tổn thương theo các nguồn NuGet đã truy vấn. Không thay package trong bước đóng sổ này. |
| Secret scan | **PASS cho publication range đã kiểm tra** | Gitleaks quét 4 commit từ Phase 8 HEAD `3e8461e…` đến mã nguồn `10d685c…`: không phát hiện leak. Báo cáo và ảnh nghiệm thu được quét riêng trước khi commit. |
| AI visual observation | **NOT VERIFIED đủ điều kiện** | Có một lần inference thật trên Qwen3-VL 2B Q4: client 17.753 s; Ollama 17.103 s (load 12.547 s); sau chạy GPU đo 3,189 MiB/6 GiB. Ảnh có hash khác manifest và không có đánh giá chấm độc lập; đây không phải holdout hoặc nghiệm thu độ chính xác. |
| AI semantic grounding | **NO-GO** | Bằng chứng Phase 8 có tuyên bố cảnh/bệnh không được ảnh hỗ trợ và trích nguồn không bảo đảm entailment. Không có dữ liệu đủ để nâng verdict. |
| AI chat | **NO-GO / bị tắt trong B** | Release B báo image assessment/chat đều false; UI không hiện Plant Doctor. Không được diễn giải là AI đã được xác minh. |
| Sanitized database | **PASS cục bộ** | QA độc lập xác minh đúng LocalDB `MSSQLLocalDB`, đúng database, 13 migration records; 1 tài khoản demo, 1 thiết bị synthetic offline, 9 readings; 0 `DeviceCommands`, 0 Plant Doctor scans/chats; `DBCC CHECKDB` sạch. |
| Release B launcher | **PASS cho local rehearsal** | Backend/proxy chạy từ immutable release đúng SHA; manifest 117 file, 0 hash mismatch; listener PID/executable/argument/time khớp state. Start/stop thuộc launcher; sau kiểm tra, launcher đã dừng và hai port 5290/5291 không còn listener. |
| Rollback | **BLOCKED cho rollback qua schema khác** | Chưa diễn tập rollback binary với schema không tương thích hay restore backup của demo. Không có bằng chứng cho rollback database trực tiếp. |
| Browser MCP local | **PASS giới hạn** | Browser login mới qua UI thành công; dashboard mở lại sau refresh, SignalR Connected; trang Sensors hiển thị 3 mẫu tổng hợp nhiệt độ (26.1–26.7 °C), độ ẩm 61.0%, WaterLevel “Đủ nước”; trang thiết bị nêu rõ offline/stale; Commands là view-only; Camera chưa cấu hình và nút thêm camera bị disable; Irrigation báo điều khiển khóa/dry-run. Không phải MQTT/telemetry vật lý. |
| Browser AI/camera workflows | **NOT RUN / bị tắt** | Release B không expose Plant Doctor; không có camera/provider để chụp; không gửi scan/chat. |
| GitHub Actions | **NOT VERIFIED** | Không có workflow run thực tế cho HEAD này; không tuyên bố CI pass. |
| Public security / abuse protection | **BLOCKED / NO-GO** | Chưa xác minh qua Cloudflare ingress/HTTPS; CSP có lỗi console với tài nguyên Google GSI, giới hạn rate/quota còn process-local, chưa có hard cap cho active log bytes và retention đầy đủ cho DB records. Không có external SignalR/browser test. |
| Public deployment | **NOT DEPLOYED / NO-GO** | Không cấu hình DNS, bật tunnel hoặc mở endpoint. Cần xử lý P1, QA và phê duyệt public exposure riêng. |
| Physical actuator | **NO-GO** | Command creation/dispatch, MQTT và ACK subscription false; bảng command rỗng. Không điều khiển phần cứng. |

## Bằng chứng runtime Release B

Launcher sử dụng `Start-Phase9Demo.ps1 -ReleaseSha 10d685c6acc1e76dee8dc923fa8c0c608bff27f4 -DatabaseName SmartFarmMini_Phase9_Demo_6C12A4F9`. Runtime health trả database `Ready`, đúng tên DB, MQTT `Disabled`, registration false, Plant Doctor image/chat false, command creation/dispatch false và ACK subscription false. Health response có nhãn `mode=Bootstrap` vì mã hiện ánh xạ trạng thái này theo MQTT bị tắt; process được khởi chạy với `ASPNETCORE_ENVIRONMENT=Production`. Nhãn đó không phải bằng chứng runtime đang Development.

Proxy `127.0.0.1:5290` trả SPA 200 cho `/`, `/login`, `/dashboard`; `/health*`, `/swagger*`, `/openapi*`, `/openapi.json` và `/OpenAPI.json` trả 404. Backend health chỉ nghe loopback tại `127.0.0.1:5291`. Thử nghiệm trực tiếp không chạm MQTT.

### Browser evidence

- Đăng xuất rồi đăng nhập lại qua form UI bằng tài khoản demo cục bộ; sau đó logout thành công và truy cập lại `/dashboard` được chuyển về `/login`. Password/token không được ghi vào báo cáo.
- Dashboard sau refresh: SignalR hiển thị Connected, broker MQTT Disabled; thiết bị synthetic offline, giao diện thông báo số liệu gần nhất là dữ liệu cũ.
- Sensors: chọn AirTemperature cho thấy trung bình 26.4 °C, min 26.1 °C, max 26.7 °C, 3 mẫu; AirHumidity 61.0%; WaterLevel hiển thị trạng thái nhị phân “Đủ nước”; soil “Chưa hiệu chuẩn”; water temperature “Chưa tích hợp”.
- Commands: chỉ xem, “Chế độ demo chỉ xem”; không có lệnh nào.
- Cameras: chưa cấu hình provider, hành động thêm camera bị disable.
- Irrigation: trạng thái điều khiển bị khóa; không bấm hoặc gửi lệnh.
- Console có cảnh báo `THREE.Clock` deprecated và lỗi Google Identity Services do origin demo chưa được đăng ký/CSP chặn resource inline/style; đăng nhập password vẫn thành công. Google OAuth không được kiểm thử.

### Sự cố log cục bộ được xử lý

- Forensic parse cục bộ báo phát hiện 19 chuỗi JWT trong log sinh tự động, không được Git theo dõi: `.ai/test-results/phase5/backend-e2e.stdout.log`; chỉ giải mã trường `exp`, không in hoặc tái sử dụng token, cho kết quả 5 JWT duy nhất đã hết hạn, hạn cuối 2026-11-27 09:21:29 UTC. Cả 19 lần xuất hiện đã được thay bằng `[REDACTED_JWT]`, giữ nguyên log còn lại. QA độc lập xác nhận 19 marker, 0 chuỗi JWT còn lại, file bị ignore/không tracked và quét 445 file văn bản `.ai` không thấy JWT pattern. Số lượng duy nhất và thời hạn ban đầu dựa trên forensic parse trước khi redaction; QA không thể tái xác minh chúng từ bản đã làm sạch.
- Gitleaks commit-range scan vẫn là 4 commit/113.41 KB, không có leak; các báo cáo mới được quét riêng, hai ảnh được QA xem trực quan. Phát hiện cục bộ cũ không thuộc commit range candidate.

Ảnh đã xem thủ công, chỉ chứa UI và mã thiết bị tổng hợp; không có trường credential:

| Tệp | SHA-256 |
|---|---|
| `docs/qa/evidence/phase9-release-b-20261212/dashboard.jpg` | `EB9F736B44F5F8A9A96D17D05717FC8AB79A82788D0B53D38623C2655D5E5BBD` |
| `docs/qa/evidence/phase9-release-b-20261212/device-detail.jpg` | `37C8038826CA721CCE5BAAA415E8E89A766DB58D7DF3B64114CDCBD30E9C0D71` |

Hai ảnh đính kèm chỉ chứng minh Dashboard và Device Detail. Các bước Sensors, Commands, Cameras và Irrigation được ghi nhận từ snapshot/văn bản Browser MCP trong phiên, không có ảnh riêng làm artifact.

## Kiểm tra thực thi cuối

- Backend full suite: **390 passed, 31 skipped, 0 failed** theo TRX Phase 9 trước đó; không chạy lại vì source Backend không đổi sau bằng chứng này.
- Frontend: **185 passed** theo lần chạy Phase 9 trước đó; typecheck/build pass; không chạy lại vì source Frontend không đổi.
- Security focused test: **12/12** theo QA trước đó; proxy hiện tại **1/1 pass** sau sửa chặn đường dẫn OpenAPI; 3 script Release PowerShell phân tích được bằng Windows PowerShell 5.1.
- Backend vulnerability audit ở trên pass; npm audit zero vulnerability theo lần kiểm tra đã ghi trong checkpoint.
- DB sau khi dừng Release B vẫn có 13 migrations, 1 user, 1 device, 9 readings, 0 command và 0 lịch sử Plant Doctor. Chỉ đọc đúng DB Phase 9.
- Independent QA xác minh runtime/process/manifest/database/proxy độc lập trên đúng SHA. QA không chứng minh external ingress hay AI semantic quality.
- `Stop-Phase9Demo.ps1` kết thúc run `3f686c393e5c44e6814449478de5a4fb`; sau đó không còn listener ở 5290/5291. Runtime-state được xóa bởi quy trình shutdown.
- Sau lần dừng đầu, một yêu cầu Browser logout gửi muộn nhận `ERR_CONNECTION_REFUSED`; tôi khởi động lại đúng Release B, đăng nhập lại, logout qua ứng dụng, xác minh protected-route redirect rồi dừng run `71766f456ffd411389d1dc637b0822c9` bằng launcher. Đây là thứ tự kiểm tra sau shutdown, không phải lỗi khi dịch vụ đang chạy. Không còn listener 5290/5291.

## Hạn chế và việc còn cần

1. Không public demo trước khi hoàn thành và QA độc lập các P1 về proxy Cloudflare, external HTTPS/SignalR, CSP, log/DB retention và giới hạn tài nguyên toàn cục.
2. Release A tiếp tục tắt; không mô tả đầu ra Qwen là chẩn đoán hoặc kết quả AI đã đạt độ tin cậy.
3. CI GitHub chưa chạy trên commit này. Cần remote push/PR được phê duyệt riêng và workflow xanh trước release.
4. Không có camera provider trong bản demo; camera capture/Plant Doctor E2E chưa đạt.
5. Ảnh sensor là seed tổng hợp, thiết bị đang offline, MQTT tắt. Không dùng ảnh/số liệu này làm bằng chứng telemetry vật lý.
6. Cần cập nhật Google OAuth allowed origins hoặc bỏ nút OAuth khỏi bản public; chưa thay cấu hình nhà cung cấp.
7. Trước public exposure cần xác minh domain/Cloudflare account, chuẩn bị tunnel nhưng chưa kích hoạt; chỉ sau approval mới thử từ mạng ngoài.

## Verdict cuối

- **Release B local synthetic demo:** **CONDITIONAL GO** cho xem dashboard/lịch sử ở máy local; runtime đã dừng sau nghiệm thu.
- **Release A AI:** **NO-GO**.
- **Public exposure / deployment:** **NO-GO / BLOCKED**.
- **Actuator control:** **NO-GO**.

\n
