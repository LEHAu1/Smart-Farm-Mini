# Smart Farm Mini — Deadline Delivery Phase 2

**Ngày:** 07/12/2026 (Asia/Saigon)
**Nhánh tích hợp local:** `integration/deadline-delivery`
**Source candidate đã kiểm thử:** `da25b4f` — *prevent rule starvation and manual stop conflicts*
**Trạng thái:** software dry-run và API acceptance đạt trong DB disposable; Browser/hardware acceptance còn thiếu. Không push/PR.

## Kết quả thực hiện

- Hoàn tất quản lý irrigation rule, evaluation history/API, và worker periodic có giới hạn. Worker mặc định OFF; khi bật trong bài test chỉ chạy `DryRun=true`.
- Worker hiện không đề xuất `WouldStop` khi phiên manual đang chạy/chờ STOP; rule được duyệt theo keyset round-robin với wrap-around. Truy vấn phiên đã kết thúc dùng SQL `MAX(CompletedAtUtc)` theo device. Xung đột bật rule qua filtered unique index trả HTTP 409 `IRRIGATION_RULE_CONFLICT`.
- Automatic evaluator/worker chỉ ghi đánh giá, không có đường tạo `DeviceCommand` hoặc publish MQTT. History bắt buộc `IsDryRun=1` và `CommandCreated=0`.
- Cập nhật báo cáo/checklist học thuật theo source và giới hạn đã xác minh.

## Regression và QA độc lập

| Phạm vi | Kết quả | Phạm vi bằng chứng |
|---|---|---|
| Backend full regression trên integration source | **320 passed, 25 skipped, 0 failed** | 25 test SQL opt-in bị skip trong lượt này. |
| Backend auto-irrigation unit/controller focused | **38/38 PASS độc lập** | QA rerun trên commit fix. |
| SQL integration cho fairness, 250 ended sessions và concurrent rule enable | **3/3 PASS developer; 2/2 PASS độc lập** | LocalDB disposable, 11 migrations; không dùng DB chia sẻ. |
| Frontend | **146/146 PASS** | Lượt đầu dùng worker mặc định có 3 test fail do timeout/assertion dưới tải; chạy lại giới hạn 4 workers đạt đủ 146. |
| Frontend typecheck/build | **PASS** | Build còn cảnh báo chunk lớn: Three vendor ~540 KB, scene ~892 KB. |
| EF model drift | **PASS** | `No changes have been made to the model since the last migration.` 11 migrations. |
| `git diff --check` | **PASS** | Source/docs candidate. |

Independent QA xác nhận ba vấn đề đã xử lý: manual-session recommendation, fairness/large ended-session set, và mapping lỗi cạnh tranh thành 409. Migration/ModelSnapshot không đổi trong safety-fix commit. Giới hạn: cursor fairness ở từng process, chưa phối hợp nhiều Backend instance; unique history index vẫn deduplicate rule/bucket.

## Runtime E2E cô lập

Database duy nhất sử dụng: `SmartFarmPhase2Runtime_20261207_A4B8C2` trên LocalDB `MSSQLLocalDB`. Đây là DB disposable mới, không phải `SmartFarmMiniDb` hay E2E cũ. 11 migration records hiện diện; không có model drift.

Backend `Testing` chạy cổng 5291 trên source sau fix. Health: đúng database, DB Ready, MQTT Disabled, telemetryReady=false, command creation=false, dispatch=false, ACK subscription tắt. Automatic evaluation được bật riêng cho runtime test nhưng DryRun=true và calibration verification=false. Không khởi động broker.

API smoke trên test accounts/device xác nhận register → login → `/api/Auth/me`; device ownership và cross-owner denial (HTTP 403); Dashboard/system-health, sensor latest/history/aggregates và Alerts list/summary trả lời được trên fixture rỗng; rule create/toggle và evaluation history hoạt động; pageSize 101 bị HTTP 400. Manual irrigation start và generic pump request bị từ chối HTTP 409. Synthetic camera provider tạo snapshot/JPEG và stream MJPEG; đây không phải camera vật lý.

Read-only SQL hậu kiểm trên đúng fixture:

| Bảng | Số dòng |
|---|---:|
| Users / Devices | 4 / 2 |
| IrrigationRules / IrrigationEvaluationHistory | 1 / 4 |
| DeviceCommands / SensorReadings | 0 / 0 |
| Cameras / CameraSnapshots | 1 / 1 |

Cả 4 evaluation đều `IsDryRun=1, CommandCreated=0`; không có telemetry/alert giả lập. Các account/device/rule/camera/snapshot này chỉ thuộc DB test disposable.

Frontend Vite được mở ở `http://127.0.0.1:5292`, API URL ghim vào backend 5291, E2E mode/control-disabled bật. GET `/`, `/login`, `/dashboard`, `/cameras`, `/irrigation` đều HTTP 200 SPA; module API config xác nhận backend 5291.

**Browser MCP: PARTIAL PASS.** Browser MCP extension đã kết nối Chrome. `/login` và `/register` render thực tế; ảnh chụp login ghi nhận trong phiên MCP. Gửi form login rỗng làm hai trường hiện invalid; không phát request đăng nhập. Truy cập trực tiếp `/dashboard` khi chưa có session chuyển về `/login?returnUrl=...`. Chưa có credential test để thực hiện fresh login/dashboard UI. Vì vậy auth UI và route protection có bằng chứng, nhưng Dashboard, telemetry realtime/refresh và control visibility chưa được Browser-acceptance trong Phase 2.

Console có lỗi độc lập: Google OAuth trả 403 vì origin hiện tại không được cho phép; font của scene 3D bị CORS trong iframe; `THREE.Clock` deprecated và FedCM AbortError. Login page vẫn render, không thấy trang trắng hoặc React render exception trong các trang đã mở.

## Database, MQTT và phần cứng

- Database: chỉ disposable fixture được tạo/migrated. Không truy cập hoặc thay đổi `SmartFarmMiniDb` hay E2E databases cũ.
- MQTT: tắt ở Backend runtime. Không connect/publish tới broker thật.
- Telemetry: không tạo sensor rows trong fixture; physical telemetry chưa được thử trong runtime Phase 2.
- Camera: source build evidence và synthetic API runtime có sẵn; ESP32-CAM chưa flash/test vật lý. Operator xác nhận có board và programmer, nhưng chưa cấp flash approval.
- Soil calibration: chưa có mẫu ADC khô/ẩm; không đặt giá trị giả.
- Pump/relay: firmware hiện không triển khai output relay/pump. Manual/automatic command creation và dispatch giữ tắt. **ACTUATOR_CONTROL: NO-GO.**

## Báo cáo học thuật và bàn giao Git

`docs/project-report-draft.md` và `docs/demo-submission-checklist.md` đã refresh cho 11th migration, rule worker dry-run/API/UI và bằng chứng Phase 2; vẫn cần thông tin trường/sinh viên, screenshot thật và hoàn tất những phần phụ thuộc hardware. Operator guide nằm tại `.ai/HARDWARE_INTEGRATION_OPERATOR_GUIDE.md`.

Nhánh `integration/deadline-delivery` là Git ref local bền vững trong repository gốc; TEMP worktree chỉ là checkout thao tác. Có thể khôi phục worktree bằng:

```powershell
git worktree add '<đường-dẫn-lâu-dài>' integration/deadline-delivery
```

Remote push đã bị automatic approval review chặn trước đó; không thử lại hoặc bypass. Không có PR/CI. Cần dùng luồng approval được hỗ trợ để xuất bản.

## Việc còn lại trước deadline

1. Dùng test account được operator biết để hoàn tất đăng nhập, dashboard, control visibility và realtime UI qua Browser MCP.
2. Lấy ADC khô/ẩm thực nghiệm khi sẵn sàng; sau review mới áp calibration.
3. Flash ESP32-CAM chỉ sau phê duyệt riêng; kiểm tra auth/JPEG/MJPEG trong LAN cô lập.
4. Hoàn thiện academic report/screenshots/presentation từ dữ liệu thật, phân biệt synthetic với physical.
5. Hoàn tất code freeze trước 10/12; nộp ngày 11/12.

**Verdict:** software MVP dry-run/API/runtime trên disposable fixture **PASS**; Browser login/register rendering và protected-route smoke **PARTIAL PASS**, full authenticated UI acceptance còn thiếu; camera/soil hardware **NOT VERIFIED**; demo chỉ phù hợp trình bày telemetry/software với simulation được gắn nhãn; **ACTUATOR_CONTROL NO-GO**.
