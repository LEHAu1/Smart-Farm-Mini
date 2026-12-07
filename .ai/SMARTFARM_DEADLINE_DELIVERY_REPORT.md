# Smart Farm Mini — Deadline Delivery Checkpoint

> **Latest status (07/12/2026):** Use [SMARTFARM_DEADLINE_DELIVERY_PHASE2_REPORT.md](SMARTFARM_DEADLINE_DELIVERY_PHASE2_REPORT.md) for the current integration head and Phase 2 results. This earlier report body is a historical checkpoint; later automatic-irrigation implementation, API/runtime evidence and updated test counts supersede it. Current verdict: software dry-run/runtime isolated PASS, Browser login/register/protected-route smoke PARTIAL PASS (authenticated UI not run), physical camera/soil/actuator NOT VERIFIED, ACTUATOR_CONTROL NO-GO.

**Ngày:** 07/12/2026 (Asia/Saigon)
**Nhánh tích hợp local:** `integration/deadline-delivery`
**HEAD:** `fbec1fe` (`fix(irrigation): preserve safe ack and stop expiry semantics`)
**Source working tree:** sạch trước các cập nhật tài liệu bên dưới. Không push hoặc tạo PR trong checkpoint này.

## Tóm tắt

Đã tích hợp camera software MVP, dry-run irrigation evaluator và bounded manual irrigation workflow vào nhánh tích hợp local. Các cờ tạo command, dispatch và ACK subscription vẫn tắt. Không có thao tác trên database dùng chung, broker MQTT thật, ESP32-CAM, relay hoặc bơm.

## Bằng chứng kiểm thử

| Phạm vi | Kết quả | Bằng chứng / giới hạn |
|---|---|---|
| Backend tích hợp | **311 passed, 22 skipped, 0 failed** | `dotnet test` trên `fbec1fe`; 22 test SQL opt-in không thuộc lượt full suite. |
| Backend irrigation/ACK tập trung | **26/26 PASS** | Bao gồm lệnh hết hạn, STOP reconciliation, ACK muộn và `Completed` trước expiry. |
| SQL manual-start concurrency | **1/1 PASS** | Fixture LocalDB duy nhất, disposable và được giữ lại; không kết nối MQTT, không gửi command. |
| QA độc lập irrigation | **97/97 PASS; SQL 1/1 PASS** | Fresh build output/worktree; diff check sạch. QA xác nhận các sửa expiry và ACK. |
| Frontend | **142/142 PASS** | Chạy độc lập trên commit UI tích hợp tương ứng. |
| Frontend typecheck/build | **PASS** | Build có cảnh báo chunk 539.69 kB và 891.63 kB; không phải lỗi build. |
| Camera runtime API | **PASS trong môi trường cô lập** | Register/login, create/list, validation, owner isolation và snapshot/JPEG retrieval với synthetic provider. Provider báo Offline theo thiết kế; không phải bằng chứng camera vật lý. |
| Browser acceptance | **BLOCKED** | Browser MCP bridge hiện không kết nối; không dùng đường vòng. |
| Phần cứng | **NOT VERIFIED** | Operator xác nhận có ESP32-CAM và bộ nạp. Chưa flash hoặc thử nghiệm vật lý; cần phê duyệt riêng. |

Lượt unit-test ban đầu của tác giả bị testhost timeout; sau đó lượt tích hợp mới đạt 311 test, focused tests đạt 26/26 và QA độc lập đạt 97/97. Kết quả timeout được giữ trong lịch sử, không tính là PASS.

## Thay đổi tích hợp chính

- Camera: API/runtime MVP, frontend và reference firmware ESP32-CAM; migration được kiểm tra trên disposable fixture, không áp dụng vào database dùng chung.
- Automatic irrigation: evaluator thuần, side-effect-free và luôn dry-run; kiểm tra safety gates. Chưa có worker/rule-evaluation history/API đủ để coi automatic irrigation software hoàn tất.
- Manual irrigation: owner-scoped start/stop, giới hạn thời lượng, idempotency, chống cạnh tranh, safety gates, trạng thái pending/ACK rõ nghĩa và UI dùng endpoint bounded.
- Khi lệnh START/STOP Pending quá hạn hoặc trạng thái thực tế chưa rõ, API yêu cầu reconciliation và giữ session chặn an toàn. ACK/Completed đến muộn bị bỏ qua; `Completed` một pha trước expiry được hỗ trợ.
- Appsettings giữ `ManualIrrigation.Enabled=false`, command creation=false, dispatch=false và ACK subscription trống. Đây là cấu hình bắt buộc cho bản demo hiện tại.

## Cơ sở dữ liệu và thiết bị

Chỉ tạo/ghi vào LocalDB fixtures có tên duy nhất phục vụ SQL integration; các fixture giữ lại để kiểm tra, không tự xóa. Migration rehearsal không tác động `SmartFarmMiniDb`. Không publish MQTT, không flash firmware, không vận hành bơm/relay. SQL concurrency test tạo record giả trong fixture disposable; đó không phải lệnh được dispatch.

## Trạng thái mốc bàn giao

- `MONITORING_RUNTIME_COMPLETE`: **PASS theo bằng chứng Sprint 4 trước đó**.
- `CAMERA_SOFTWARE_COMPLETE`: **PASS có giới hạn**, runtime HTTP cô lập với synthetic provider; Browser và camera vật lý chưa xác minh.
- `CAMERA_PHYSICAL_VERIFIED`: **NO**.
- `MANUAL_IRRIGATION_SOFTWARE_COMPLETE`: **PASS cho workflow phần mềm fail-closed**, chưa sẵn sàng cho vận hành thực.
- `MANUAL_IRRIGATION_PHYSICAL_VERIFIED`: **NO**.
- `AUTOMATIC_IRRIGATION_SOFTWARE_COMPLETE`: **NO** — dry-run evaluator mới là phần lõi, chưa có toàn bộ rule-management/evaluation workflow.
- `AUTOMATIC_IRRIGATION_PHYSICAL_VERIFIED`: **NO**.
- `SOIL_CALIBRATION_VERIFIED`: **NO**.
- `FINAL_INTEGRATION_COMPLETE`: **NO** — Browser acceptance/remote PR chưa hoàn tất.
- `PROJECT_REPORT_COMPLETE`: **NO** — có bản nháp và checklist, cần hoàn thiện, đối chiếu nguồn và chèn bằng chứng cuối.
- `DEMO_READY`: **CONDITIONAL** cho demo telemetry/software; không trình bày điều khiển vật lý là đã hoạt động.
- `ACTUATOR_CONTROL`: **NO-GO**.

## PR và blockers

Camera branch chưa được push/tạo PR. Thử push trước đó bị automatic approval review từ chối vì thao tác remote ngoài quyền được duyệt tại runtime. Không thử bypass hoặc chuyển sang công cụ khác. Cần xử lý qua approval path được hỗ trợ trước khi publish.

Còn mở:

1. Khôi phục Browser MCP bridge và chạy camera/manual UI acceptance trên runtime an toàn.
2. Phê duyệt riêng trước mọi flash ESP32-CAM hoặc kiểm thử thiết bị vật lý.
3. Hoàn thiện automatic irrigation software workflow nhưng giữ mặc định OFF.
4. Hoàn thiện báo cáo học thuật, slide/demo script, ảnh chụp và evidence matrix.
5. Chỉ publish PR khi remote-write approval khả dụng; không bật điều khiển phần cứng.

**Kết luận:** bản tích hợp local có regression software tốt và manual control vẫn fail-closed. Chưa đạt full delivery/PR publication; actuator remains NO-GO.
