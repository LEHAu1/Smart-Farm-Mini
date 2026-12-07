# SMART FARM MINI — DEMO & SUBMISSION CHECKLIST

**Cập nhật:** 07/12/2026
**Mục đích:** Chuẩn bị demo telemetry-only và hoàn thiện báo cáo học thuật. Cập nhật status theo bằng chứng cuối trước ngày nộp.

## 1. Presentation outline

1. Đề tài, vấn đề và mục tiêu.
2. Scope: telemetry monitoring, dashboard, lịch sử/cảnh báo; phân biệt phần đã xác minh và phần pending.
3. Kiến trúc: ESP32 → MQTT broker → ASP.NET Core → SQL Server → REST/SignalR → React.
4. Hardware demo: ESP32 DevKit, DHT11, phao, YL-69 raw ADC; nêu soil chưa hiệu chuẩn, WaterTemperature chưa có phần cứng.
5. Backend/database: Clean Architecture, auth/owner scope, telemetry persistence, aggregate/alerts.
6. Giao diện: Login, Dashboard, Devices, Sensors, Alerts; camera nếu browser/API acceptance được hoàn tất.
7. MQTT/SignalR: topic/payload, QoS 1 và realtime.
8. Camera software: private provider proxy, snapshots; build evidence không đồng nghĩa camera thật hoạt động.
9. Irrigation: rule/log/command software hiện có; pump controls disabled; physical control NO-GO.
10. Test results, giới hạn, hướng phát triển và kết luận.

## 2. Demo walkthrough — telemetry-only, 7 phút

| Thời gian | Nội dung | Câu nhấn mạnh |
|---|---|---|
| 0:00–0:45 | Giới thiệu bài toán và mục tiêu | Đây là hệ thống giám sát telemetry IoT; không trình bày điều khiển vật lý là đã hoạt động. |
| 0:45–1:30 | Kiến trúc end-to-end | ESP32 → MQTT → Backend → SQL → REST/SignalR → React. |
| 1:30–2:30 | Login, Dashboard, device | Chỉ đăng nhập bằng tài khoản demo; che credentials. Nêu DeviceCode, trạng thái và timestamp. |
| 2:30–3:30 | Sensor readings/history | AirTemperature/AirHumidity và WaterLevel nhị phân; SoilMoisture chưa hiệu chuẩn. |
| 3:30–4:15 | Realtime và persistence | Chờ một telemetry cycle thật, chỉ nói realtime nếu quan sát được; refresh chứng minh dữ liệu đã lưu. |
| 4:15–5:00 | Alerts | Mở alerts hiện có; không tạo fake alert. Nêu resolution/recovery theo dữ liệu thật. |
| 5:00–5:45 | Camera software | Chỉ trình diễn nếu Browser acceptance đã PASS. Synthetic provider phải có nhãn test; nếu không, trình bày sơ đồ/API evidence thay vì giả lập ảnh thật. |
| 5:45–6:30 | Irrigation software safety | Hiển thị configuration/dry-run/status, không bấm Start/Stop và không tạo command; giải thích dispatch bị tắt. |
| 6:30–7:00 | Hạn chế và kết luận | Camera vật lý, soil calibration, automatic workflow và actuator chưa được nghiệm thu; ACTUATOR_CONTROL NO-GO. |

### Trước demo

- [ ] Xác nhận branch/commit và service đúng môi trường.
- [ ] Kiểm tra Backend health: database identity, MQTT/subscription nếu telemetry demo, command creation/dispatch false, ACK subscription off.
- [ ] Xác nhận Frontend gọi đúng Backend.
- [ ] Mở Serial Monitor chỉ để quan sát telemetry; không paste secrets.
- [ ] Không gửi MQTT command; không click Start/Stop; không điều khiển relay/bơm.
- [ ] Synthetic camera/evaluation data, nếu có, phải được nhận diện là dữ liệu test/dry-run.
- [ ] Chuẩn bị screenshot/log fallback đã rà soát privacy và secrets.
## 3. Screenshot/evidence checklist

- [ ] Ảnh wiring thật và pin mapping đã kiểm tra.
- [ ] Serial telemetry đã lọc thông tin cá nhân; không có config/password/token.
- [ ] Backend health output chỉ giữ database identity và safe flags.
- [ ] Dashboard và sensor timestamps.
- [ ] Sensors history/aggregate chart.
- [ ] Alerts list/summary/filter.
- [ ] Camera list/detail chỉ sau Browser acceptance; nhãn synthetic rõ.
- [ ] Test summary/CI và SQL fixture evidence, không kèm dữ liệu cá nhân.
- [ ] Mỗi ảnh ghi ngày giờ, source revision, test environment và người xác nhận.
- [ ] Không đưa JWT, refresh token, credentials, private camera image hay database backup vào Git/report.

## 4. Test evidence matrix

| Hạng mục | Trạng thái gần nhất | Evidence cần gắn | Ghi chú |
|---|---|---|---|
| Auth/protected routes | Browser acceptance lịch sử PASS; xác nhận acceptance cuối | Browser checkpoint + tests | Không quay password/token. |
| DHT11/float telemetry | HIL PASS tại Sprint 4 checkpoint | Serial + broker/backend/SQL/UI timestamps | Không nói đã chạy lại Sprint 5. |
| Soil calibration | NOT VERIFIED | ADC khô và đất ẩm đo thực tế | Ngâm probe trong nước không thay hiệu chuẩn đất. |
| WaterTemperature | NOT IMPLEMENTED trong demo hardware | BOM + source | Không trình bày số giả lập là sensor thật. |
| History/aggregation | PASS theo Sprint 4 evidence | API/SQL comparison + UI | Nêu giới hạn range và UTC semantics. |
| Alerts | PASS theo Sprint 4 evidence | worker logs + SQL/UI | Ghi rõ source revision. |
| Camera API/UI | Isolated hosted runtime PASS với synthetic provider; Browser MCP BLOCKED | runtime test output + Browser evidence khi bridge hoạt động | Không tương đương camera vật lý. |
| Camera SQL migration | PASS trên disposable DB | isolated fixture/TRX | Chưa apply live. |
| ESP32-CAM firmware | PlatformIO build + independent build PASS | sanitized output + commit | Không flash. |
| Camera physical | NOT VERIFIED | board/stream test sau approval flash | Operator xác nhận có ESP32-CAM và programmer; chưa flash/test. |
| Manual irrigation software | Workflow bounded fail-closed đã tích hợp; focused 26/26 và QA độc lập 97/97 PASS; SQL concurrency 1/1 | test output, SQL disposable fixture, source revision | Không xác minh phần cứng; flags vẫn tắt. |
| Automatic irrigation | Evaluator dry-run PASS; worker/evaluation history/API chưa hoàn tất tại revision hiện tại | evaluator tests + API/runtime evidence khi có | Calibration chưa verified nên watering thật phải bị chặn. |
| Pump/relay physical | NO-GO | bench evidence và approval riêng | Không thao tác trong demo telemetry-only. |

## 5. Hardware/component inventory

| Component | Vai trò | Evidence/qualification |
|---|---|---|
| ESP32 DevKit V1 | Telemetry node | Existing firmware; dùng đúng môi trường đã kiểm tra. |
| DHT11 | Air temperature/RH | HIL response được ghi tại checkpoint trước. |
| YL-38 + YL-69 | Raw ADC GPIO34 | Chưa calibrated thành soil percentage; điện cực điện trở có nguy cơ ăn mòn. |
| Float switch | Binary water state GPIO27 theo README | Cần xác nhận cực tính; không đo phần trăm liên tục. |
| Relay / pump output | Chưa có relay GPIO/actuator output trong firmware hiện tại | Source audit: command action bị từ chối; chưa có relay pin mapping được hỗ trợ | Không nối relay/pump vào board firmware này. ACTUATOR_CONTROL NO-GO. |
| Mini pump/tubing | Irrigation hardware mục tiêu | Chưa thao tác trong task này; cần xác nhận dòng khởi động và fail-safe. |
| Nguồn 5V ổn định | Board/relay/pump theo sơ đồ | Xác minh polarity/current/common ground trước bench test được duyệt. |
| ESP32-CAM AI Thinker + OV2640 | Camera reference | User báo có board; chưa xác minh board revision/camera stream. |
| USB-to-serial | Programming/debug | Flash cần approval riêng; kiểm tra logic voltage/GND/boot pins. |
| PC, SQL Server, MQTT broker | Local services | Kiểm tra DB/broker identity trước khi chạy, không log secrets. |

## 6. Final submission checklist

- [ ] Điền thông tin trường/sinh viên/giảng viên theo template.
- [ ] Gắn từng PASS với report, log, test revision cụ thể.
- [ ] Phân biệt source review, unit tests, SQL fixture, synthetic provider, Browser runtime và physical HIL.
- [ ] Đối chiếu ERD với migration/schema hiện hành.
- [ ] Chỉ chèn screenshot đã được phép và redact dữ liệu cá nhân.
- [ ] Cập nhật manual/automatic irrigation status sau tích hợp.
- [ ] Cập nhật Browser/camera/hardware status bằng evidence mới.
- [ ] Ghi limitations, test skipped và blockers.
- [ ] Chạy regression cuối phù hợp source revision.
- [ ] Quét secrets, token, database files, test artifacts, private camera images trước nộp.
- [ ] Kiểm tra PDF/Word layout theo template trường.
- [ ] Chuẩn bị fallback recording telemetry-only nếu broker/device mất kết nối.
- [ ] Xin approval trước flash, migration, MQTT command, relay hoặc pump.

## 7. Deadline

- Software feature freeze: 09/12 buổi tối.
- Code freeze target: 10/12 12:00 Asia/Saigon.
- Submission deadline: 11/12.
- Hardware blockers: soil ADC samples cho khô/ẩm; camera runtime; edge-safe pump/relay acceptance.
- Chính sách demo: ưu tiên monitoring software ổn định và nêu hạn chế trung thực; không vượt safety gate hoặc tạo kết quả giả.
