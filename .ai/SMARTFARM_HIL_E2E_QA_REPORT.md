# Smart Farm Mini — HIL E2E QA Checkpoint

**Ngày cập nhật:** 27/11/2026  
**Branch:** feature/iot-end-to-end-integration  
**Checkpoint:** PHASE_5 completed; PHASE_4C conditionally passed  
**State:** CONDITIONAL GO cho demo telemetry-only nội bộ; NO-GO cho điều khiển bơm/relay. MQTT credential ESP32 từng bị lộ vẫn là rủi ro chưa xử lý; operator chấp nhận tiếp tục demo cục bộ với rủi ro được ghi rõ.  
**Next action:** Chỉ dùng Dashboard để xem telemetry. Không dùng nút điều khiển; không flash firmware. Xoay vòng credential và xác minh trạng thái bơm trước khi dùng chức năng điều khiển.

## PHASE 0 — Environment preflight

| Kiểm tra | Trạng thái | Bằng chứng |
|---|---|---|
| Git branch | PASS | feature/iot-end-to-end-integration |
| Working tree | PASS | Có thay đổi/artifact chưa commit từ các tác vụ trước; không chỉnh sửa hoặc revert chúng trong phiên này. |
| LocalDB/DB identity | PASS | SQL Server LAPTOP-UKV16E8V\LOCALDB#EF965CAD; DB_NAME=SmartFarmMini_E2E_Fresh_20261126; ONLINE; đủ 7 migration records. |
| Frontend | PASS | http://127.0.0.1:5173 trả HTTP 200. |
| Backend | PASS | http://127.0.0.1:5206/health/ready trả HTTP 200; databaseName đúng Fresh E2E. Không khởi động process mới. |
| MQTT safety | PASS | EMQX Connected, TLS 8883, exact telemetry topic, GrantedQoS1, CommandDispatchEnabled=false, ACK subscription=false. |
| Device identity/ownership | PASS | FARM-ESP32-001 tồn tại đúng một lần, active, thuộc E2E user farm-e2e-449450773a06422ca70ebff12a0ac991@example.test. |
| Firmware safety config | PASS (source/config read-only) | Ignored config.h đã kiểm tra chỉ các giá trị không nhạy cảm: DeviceCode khớp, TelemetryOnly=true, EMQX host khớp, TLS=true, port 8883, ESP32 username khớp, CA có certificate content. Không đọc/in credential. |
| Command activity | PASS | Backend dispatch false; fresh DB có 0 DeviceCommands. Không publish MQTT. |

### Hiện trạng dịch vụ

Backend và frontend đã tồn tại trước khi kiểm tra; PID/cổng hiện tại là Backend 20972/5206 và Vite 39368/5173. Tác vụ này không start/stop các process.

## PHASE 1 — Physical telemetry & SQL persistence

**Operator evidence:** xác nhận thiết bị đang bật/MQTT connected và gửi ảnh Serial Monitor. Ảnh hiển thị `MQTT connected`, DHT raw 24.4 °C / 72.6% RH, YL-69 raw ADC diagnostic (chưa hiệu chuẩn, không publish SoilMoisture), cùng ACK cho AirTemperature, AirHumidity và WaterLevel.

**Result: PASS cho ba loại telemetry firmware hỗ trợ.**

- SQL QA độc lập chỉ truy vấn `SmartFarmMini_E2E_Fresh_20261126`; identity LocalDB và tên DB khớp. Sau khi reload dashboard, latest persisted values là 24.70 °C, 70.70%, WaterLevel 0.00%, nhận lúc 09:04:47–48 UTC; thiết bị active/online, LastSeenAtUtc 09:04:48 UTC.
- Từ baseline 08:58:15 UTC, QA thấy 10 reading mới cho mỗi loại AirTemperature, AirHumidity, WaterLevel. Tại 09:02:07 UTC, giá trị mới nhất là 24.60 °C, 71.50%, WaterLevel 0.00%; thiết bị active/online, LastSeenAtUtc 09:02:09 UTC.
- Tổng trước baseline là 210; sau đó tăng tối thiểu 30 bản ghi. `DeviceCommands` vẫn bằng 0.
- Ảnh Serial Monitor xác nhận MQTT connected và ESP32 báo telemetry ACK. SQL cho thấy các reading mới cùng thời gian. Không có MessageId/timestamp hiển thị trong ảnh để chứng minh đối sánh từng ACK với từng SQL row; nguồn vật lý được xác nhận bởi operator cùng ảnh serial, còn SQL xác nhận persistence.
- WaterLevel ở firmware là trạng thái phao nhị phân biểu diễn 0/100%, không phải phép đo liên tục. Soil probe chỉ được log raw ADC và chưa có hiệu chuẩn/publish phần trăm; không có cơ sở báo độ ẩm đất hiện tại. Firmware không phát AirTemperature ngoài DHT, AirHumidity, WaterLevel; WaterTemperature cũng chưa được phát.

## PHASE 2 — Dashboard realtime & refresh persistence

**Browser MCP:** Chrome tại `http://127.0.0.1:5173/dashboard`; không điều khiển phần cứng.

| Kiểm tra | Kết quả | Bằng chứng |
|---|---|---|
| Frontend/Backend/MQTT/SignalR status | PASS | UI hiển thị ASP.NET Healthy, MQTT Connected, SignalR WebSocket Connected và thời gian thực đã kết nối. |
| Dashboard sensor values | PASS | Dashboard hiển thị nhiệt độ không khí 24.6–24.7 °C, độ ẩm không khí 70.8–71.0%, mực nước 0.0%; một thiết bị Online. Các giá trị cùng dải với SQL/Serial. |
| Live update không reload | PASS | Trong 12 giây, humidity đổi từ 71.0% sang 70.9% trong khi dashboard tiếp tục báo SignalR Connected. |
| Refresh persistence | PASS | Reload cùng dashboard; trang vẫn ở `/dashboard`, SignalR Connected, và dữ liệu lưu gần nhất hiển thị lại (24.6 °C, 70.8%, WaterLevel 0.0%). Ngay sau đó SQL QA xác nhận sample mới hơn đã được lưu: 24.70 °C, 70.70%, 0.00%. |
| Soil moisture / water temperature | NOT APPLICABLE TO CURRENT FIRMWARE DATA | Cards hiển thị `--`; firmware hiện không publish hai loại này. |
| Pump state | NOT VERIFIED PHYSICALLY | UI nói Backend ghi nhận tạm dừng và chưa có phản hồi trạng thái bơm vật lý. Không nhấn nút tưới. |

Ảnh Browser MCP được chụp sau reload; UI đồng thời cho thấy dịch vụ Healthy/Connected, 1 device Online, sensor cards và trạng thái bơm chưa xác nhận vật lý.

## PHASE 3 — Operator power-off & offline detection

**Operator action:** operator báo đã rút nguồn ESP32. Backend/frontend tiếp tục chạy; agent không thao tác nguồn.

**Result: PASS cho power-off → Offline propagation; MQTT reconnect/recovery chưa chạy.**

- Browser MCP hiển thị Online 0 / Offline 1 sau khi thiết bị mất nguồn.
- Dashboard giữ các giá trị cảm biến cuối cùng (24.7 °C, RH 70.3%, water-level 0.0%) đồng thời hiển thị device Offline; đây là dữ liệu cuối đã lưu, không phải bằng chứng thiết bị vẫn gửi dữ liệu.
- Independent SQL QA chỉ truy vấn Fresh E2E DB. Hai snapshot cách nhau 30 giây (09:08:30 và 09:09:00 UTC) cùng xác nhận `IsOnline=false`; `LastSeenAtUtc` giữ nguyên 09:06:49.751Z.
- `SensorReadings` giữ nguyên 323 rows; reading cuối `ReceivedAtUtc=09:06:49.758Z`. Không có telemetry mới sau khi mất nguồn trong khoảng quan sát.
- `DeviceCommands=0`; không gửi MQTT message/command và không có thao tác actuator.
- Mốc `LastSeenAtUtc` cuối và ngưỡng source mặc định 90 giây cùng chu kỳ kiểm tra 30 giây phù hợp với chuyển Offline sau khi heartbeat ngừng. Đây là tương thích với cấu hình source; không khẳng định cấu hình runtime của ngưỡng đã được health endpoint công bố.

### PHASE 3b — Recovery sau khi operator bật lại nguồn

**Operator actions:** operator báo đã bật lại ESP32, sau đó xác nhận MQTT đã kết nối. Agent không điều khiển nguồn.

**Result: PASS sau khi MQTT kết nối lại.** Ghi chú: cửa sổ giám sát 90 giây đầu sau thông báo bật nguồn chưa thấy dữ liệu; sau khi operator báo MQTT đã kết nối, telemetry được xác nhận trở lại.

- Browser MCP chuyển về Online 1 / Offline 0. Dashboard tiếp tục hiển thị ASP.NET Healthy, MQTT Connected và SignalR Connected; nhiệt độ/độ ẩm thay đổi trong lần đọc kế tiếp.
- Independent QA chạy read-only trên đúng `SmartFarmMini_E2E_Fresh_20261126`; hai snapshot cách nhau khoảng 8 giây đều xác nhận `IsOnline=true`.
- `LastSeenAtUtc` tăng từ 09:19:38.229Z lên 09:19:48.306Z. Reading counts tăng từ AirTemperature/AirHumidity/WaterLevel = 122/122/120 lên 123/123/121; cả ba loại đều có `ReceivedAtUtc` mới.
- `DeviceCommands=0` ở cả hai snapshot. Không publish lệnh, không kích hoạt actuator.
- Kết luận: power-off chuyển Offline và khôi phục nguồn/MQTT cho telemetry trở lại đã được chứng minh. Do khoảng trống giữa lần monitor đầu và lúc operator xác nhận MQTT connected, thời gian reconnect tự động chính xác chưa được đo.

## PHASE 4A — DHT11 temperature response

**Preflight:** PASS. Health endpoint xác nhận `databaseName=SmartFarmMini_E2E_Fresh_20261126`, database/MQTT Ready, TLS 8883, telemetry subscription GrantedQoS1, `commandDispatchEnabled=false`, ACK subscription disabled và thiết bị registered/active. SQL xác nhận đúng LocalDB instance, thiết bị online, đúng owner và `DeviceCommands=0`.

**Operator action:** đưa lòng bàn tay cách DHT11 khoảng 5–10 cm trong 20–30 giây; không chạm PCB hoặc dùng nước/vật nóng.

**Result:** response quan sát được PASS; độ chính xác/hiệu chuẩn INCONCLUSIVE vì không có nhiệt kế/ẩm kế tham chiếu độc lập và RH tăng gần 100%.

| Thời điểm UTC | AirTemperature SQL | AirHumidity SQL | Ghi chú |
|---|---:|---:|---|
| Baseline | 25.70 °C (SQL, 09:22:17Z) | 70.70% (SQL, 09:22:18Z); Dashboard trước đó 66.9% lúc 16:22:08 local | SQL values là baseline ngay trước thao tác. Dashboard sample cũ hơn khoảng 10 giây, không coi hai mức RH là cùng một sample. |
| 09:23:59Z | 30.50 °C | 95.80% | Reading mới sau thao tác; thiết bị Online. |
| 09:24:09Z | 31.10 °C | 97.30% | SQL khớp dashboard trong lần đọc 16:23:49 local. |
| 09:24:19Z | 31.70 °C | 98.50% | Tăng tiếp; readings và LastSeen tiến lên. |
| 09:24:29Z | 32.00 °C | 99.10% | Dashboard tiếp tục báo SignalR Connected. |
| 09:24:39Z | 32.40 °C | 99.60% | Giá trị số trong khoảng biểu diễn RH 0–100%. |
| 09:24:49Z | 32.60 °C | 99.70% | Kết thúc khoảng quan sát khoảng 50 giây. |

- Nhiệt độ tăng **+6.90 °C** so với baseline SQL 25.70 °C trong khoảng quan sát; RH tăng **29.00 điểm phần trăm** so với baseline SQL 70.70%. Dashboard trước đó hiển thị 66.9% nhưng timestamp sớm hơn, nên không dùng để tính delta. Không áp ngưỡng do người kiểm thử tự đặt.
- Browser MCP cho thấy dashboard cập nhật trực tiếp, device Online 1 / Offline 0; các lần đọc dashboard và SQL cùng xu hướng. SQL có timestamp/reading mới mỗi chu kỳ, DeviceCommands vẫn 0.
- Không thể tách riêng ảnh hưởng nhiệt từ bàn tay khỏi hơi ẩm/khí thở gần cảm biến; mức RH gần trần cần được xác nhận bằng cảm biến tham chiếu trước khi kết luận độ chính xác. Đây là kiểm tra phản hồi, không phải hiệu chuẩn.
- WaterLevel giữ 0.00%; không có SoilMoisture hoặc WaterTemperature telemetry. Không thay đổi dây/đầu dò/phao.
- Sau stimulus, 6 snapshot SQL nữa cách nhau khoảng 10 giây: lúc 09:27:39Z là 26.3 °C / 62.4%, rồi 26.2/62.9, 26.1/63.4, 26.0/64.2, 26.0/64.5, và 25.9 °C / 65.0% lúc 09:28:29Z. RH đã thấp hơn nhiều so với đỉnh 99.7%, nhưng còn drift tăng trong 50 giây; chưa dùng làm baseline ổn định cho Phase 4B.
- Qua các snapshot này thiết bị luôn Online, counts AirTemperature/AirHumidity tăng 170→175, WaterLevel 167→172, `DeviceCommands=0`.

## PHASE 4B — AirHumidity baseline

**Preflight:** vẫn đúng Fresh E2E DB; backend telemetry-only/command dispatch disabled theo health preflight, thiết bị Online và command count 0.

| Nguồn/thời điểm | Nhiệt độ | Độ ẩm | Ghi chú |
|---|---:|---:|---|
| SQL 09:30:09Z | 25.3 °C | 67.5% | Device online; no command. |
| Dashboard 16:30:53 local | 25.1 °C | 68.1% | SignalR Connected; dashboard đang nhận dữ liệu mới. |

RH tăng chậm từ 66.8% lên 67.5% qua cửa sổ quan sát trước đó, rồi Dashboard hiển thị 68.1%; do đó đã lưu baseline hiện thời nhưng ghi rõ còn drift. Operator xác nhận không có máy tạo ẩm/không thể tạo stimulus an toàn; PHASE 4B được đánh dấu BLOCKED. Không dùng nước hoặc hơi nóng sát DHT11/PCB.

## SECURITY FINDINGS — credentials

- Một lệnh đọc-only rà soát firmware đã vô tình in ra một giá trị credential từ ignored `config.h` trong đầu ra công cụ. Giá trị bí mật không được chép vào báo cáo và không được lặp lại ở đây; cần coi credential là đã lộ.
- Không thay đổi `config.h`, không đổi EMQX ACL/credential, không chạy thêm MQTT harness, không publish MQTT, không flash firmware và không thực hiện actuator action.
- Theo chỉ đạo tiếp tục local demo, credential exposure không chặn các test độc lập không cần broker. Trong Phase 5, Backend E2E kết nối EMQX chỉ để subscribe telemetry; dispatch vẫn tắt, không có publish từ QA.
- Trong lần Browser MCP đăng nhập, snapshot của biểu mẫu đã đưa mật khẩu tài khoản test autofill vào tool output. Giá trị không được lặp lại ở báo cáo; nên đổi mật khẩu tài khoản test trước khi tái sử dụng. Không có mật khẩu/token nào được ghi vào báo cáo.
- Credential ESP32 bị lộ vẫn chưa được revoke/xoay vòng xác minh. Không thay đổi ACL, credential, `config.h` hay firmware trong phiên này.

## Các phase chưa chạy

- PHASE 3 Wi-Fi/MQTT recovery sau khi operator bật nguồn và xác nhận MQTT connected: PASS; thời gian reconnect tự động chính xác NOT VERIFIED do khoảng trống quan sát.
- PHASE 4B AirHumidity deliberate stimulus: BLOCKED; operator không có thiết bị tạo ẩm mát an toàn. Không dùng nước/hơi nóng gần board.
- PHASE 4C Float switch: PASS có điều kiện; một mẫu 0% xuất hiện khi operator di chuyển phao, sau đó các mẫu ổn định ở 100%.
- PHASE 4D Soil sensor: calibrated SoilMoisture NOT IMPLEMENTED; firmware chỉ log raw ADC, không publish phần trăm.
- PHASE 5 regression suite: PASS theo kết quả chi tiết ở phần bổ sung bên dưới; có lỗi Google Sign-In 403 không ảnh hưởng đăng nhập email/mật khẩu.
- Independent QA đã rerun backend/frontend tests và kiểm tra Dashboard bằng Browser MCP; xem phần Phase 5.

## An toàn và quyết định tạm thời

- Chỉ truy cập SmartFarmMini_E2E_Fresh_20261126; không query SmartFarmMiniDb hoặc E2E databases cũ.
- Không sửa dữ liệu, migration, MQTT, firmware hoặc source. Không gửi command, không kích actuator và không commit/push/merge.
- Kết quả đã xác minh: telemetry/DB/Dashboard/SignalR E2E PASS trong phiên hiện tại; PHASE 4C PASS có điều kiện; PHASE 4A response PASS nhưng độ chính xác INCONCLUSIVE; PHASE 4B BLOCKED; calibrated SoilMoisture NOT IMPLEMENTED.
- Đây không phải xác nhận độ chính xác cảm biến đã hiệu chuẩn, SoilMoisture, WaterTemperature, trạng thái bơm vật lý, hay reconnect khi Wi-Fi bị ngắt riêng. Thời gian khôi phục chính xác sau power-cycle chưa đo được.
- Không sửa source. Không commit/push/merge. SmartFarmMiniDb và các database E2E cũ không được truy vấn trong checkpoint này.

## PHASE 4C — Float switch (bổ sung 27/11/2026)

**Operator action:** operator di chuyển thân phao, giữ nguyên dây và không thao tác relay/bơm. Operator xác nhận một mẫu `0%` xuất hiện đúng lúc đang di chuyển.

**Kết quả: PASS có điều kiện.** SQL read-only quan sát chuyển `0%` trong lúc phao di chuyển rồi ổn định `100%` ở các mẫu tiếp theo (09:49:40Z–09:50:50Z trong cửa sổ HIL ngày 26/11). Dashboard sau đó hiển thị `WaterLevel=100%`. Đây là đầu vào nhị phân của phao được biểu diễn theo 0/100%; không phải phép đo mực nước liên tục. Không có actuator nào được điều khiển trong thao tác phao.

## PHASE 5 — Regression, ownership, command safety, Dashboard (27/11/2026)

### Regression results

| Nhóm | Kết quả | Bằng chứng |
|---|---|---|
| Backend unit tests | PASS — 183 passed, 0 failed, 16 skipped / 199 total | `.ai/test-results/phase5-backend/phase5-backend.trx`. 16 test SQL opt-in được chạy riêng bên dưới. |
| SQL telemetry/command/ownership integration | PASS — 16 passed, 0 failed/skipped | `.ai/test-results/phase5-sql-integration/phase5-sql-integration.trx`; fixture LocalDB riêng, tên ngẫu nhiên; không dùng DB ứng dụng. |
| Frontend tests | PASS — 28/28, 8 files | `npm run test`. |
| Frontend typecheck | PASS | `npm run typecheck`, không lỗi TypeScript. |
| Frontend production build | PASS | `npm run build`; Vite có cảnh báo chunk JS lớn hơn 500 KB, build vẫn thành công. |
| Independent QA | PASS | QA agent độc lập rerun Backend (183 pass/16 skipped), SQL fixture (16 pass), Frontend (28 pass), typecheck/build và Browser MCP. |

Backend SQL fixture tests tạo database kiểm thử LocalDB mới, ngẫu nhiên và cô lập theo yêu cầu kiểm thử; không truy cập `SmartFarmMiniDb` hay các database E2E cũ. Không chạy migration/reset trên Fresh E2E. Test tự động không sửa source.

**Tổng hợp unique Backend tests:** 199/199 PASS qua hai lượt (183 unit tests và 16 SQL fixture tests); 16 SQL tests bị skip trong lượt mặc định nhưng được chạy riêng và PASS, nên không còn test Backend nào trong tập này chưa thực thi.

### Authentication, ownership, SQL và MQTT telemetry

- Backend E2E được khởi động tại `127.0.0.1:5206`, Frontend tại `127.0.0.1:5173`; frontend trỏ API về cổng 5206. Backend health trả `Ready`, `databaseName=SmartFarmMini_E2E_Fresh_20261126`, `mqttBroker=Connected`, TLS `8883`, exact telemetry subscription `GrantedQoS1`, `CommandDispatchEnabled=false`, ACK subscription disabled và thiết bị active.
- Database identity read-only: `LAPTOP-UKV16E8V\\LOCALDB#E26C75D0 / SmartFarmMini_E2E_Fresh_20261126`. Thiết bị `FARM-ESP32-001` tồn tại đúng một lần, active, thuộc tài khoản E2E đã đăng nhập. Không ghi dữ liệu trực tiếp bằng SQL.
- Browser MCP ghi nhận `POST /api/Auth/login` 200, `GET /api/Auth/me` 200, danh sách thiết bị/dashboard/system-health và SignalR negotiate đều 200. Trang thiết bị của tài khoản hiện đúng `FARM-ESP32-001`.
- SQL tại 08:04:59Z: thiết bị Online=1; `LastSeenAtUtc=08:04:59.491Z`. Counts hiện thời: AirTemperature=356, AirHumidity=356, WaterLevel=347; bản ghi mới nhất của cả ba sensor đến 08:04:59Z. Counts tăng so với snapshot 07:55Z trong cùng DB Fresh, chứng minh ingestion tiếp tục khi E2E Backend hoạt động.
- Dashboard hiển thị AirTemperature khoảng 24.3–24.4 °C, AirHumidity 79.7–79.8%, WaterLevel 100.0%; SoilMoisture và WaterTemperature `--` đúng với firmware hiện tại. Sau refresh, các giá trị đã lưu vẫn hiển thị.
- Khi không refresh trong khoảng 12 giây, độ ẩm trên Dashboard đổi từ 79.7% lên 79.8% và timestamp cập nhật; SQL ngay sau đó lưu AirHumidity 79.8%, WaterLevel 100%, device Online. Browser MCP hiển thị SignalR WebSocket Connected. Đây là bằng chứng live update; không phải hiệu chuẩn độ chính xác sensor.
- SQL telemetry integration tests kiểm tra duplicate MessageId, AirHumidity 120%, out-of-order readings, nhiều device, stale heartbeat và ownership/concurrency; 16/16 pass trên fixture.

### Command: created vs published vs acknowledged vs physical execution

| Bước | Kết quả |
|---|---|
| Created | PASS — 1 `START_PUMP` do operator yêu cầu; SQL giữ trạng thái Pending. |
| Published | Không có bằng chứng publish. `DispatchAttemptCount=0`; source cho thấy API chỉ lưu Pending và dispatcher là nơi publish duy nhất. Runtime hiện tại xác nhận dispatch false. Không truy vấn broker history nên không kết luận về mọi thời điểm trong quá khứ. |
| Acknowledged | NOT ACKNOWLEDGED — `AcknowledgedAtUtc=NULL`; ACK subscription đang tắt. |
| Physical execution | NOT VERIFIED — không có phản hồi firmware/ACK hay xác nhận phần cứng. Dashboard ghi Backend tạm dừng và nói rõ chưa có phản hồi trạng thái bơm vật lý. |

Tại snapshot 27/11, lệnh đó vẫn Pending nhưng hết hạn (`ExpiresAtUtc=2026-11-26T10:00:50Z`), `DispatchAttemptCount=0`, không có ACK/completion. Với runtime health hiện tại `CommandDispatchEnabled=false`, `MqttHostedService` không gọi dispatcher; `PendingCommandDispatcher` trả về trước khi query/claim lệnh; MQTT client chặn command-topic publish khi disabled. QA không tạo thêm command, không publish MQTT, không nhấn nút điều khiển.

### Browser QA findings and limitations

- Independent Browser MCP xác nhận Dashboard đang đăng nhập, API Healthy, MQTT Connected, SignalR Connected, thiết bị Online và các sensor cards có giá trị. Refresh giữ lại dữ liệu persisted; Browser QA không tương tác command controls.
- Google Identity/One Tap gọi endpoint trả 403 vì origin localhost không được phép cho client ID; FedCM ghi AbortError. Đăng nhập email/mật khẩu cục bộ vẫn thành công (login API 200). Đây là lỗi cấu hình Google Sign-In cho localhost, không làm hỏng đăng nhập thường.
- UI hiển thị transport `Negotiating…` dù status SignalR là `Connected`; hero vẫn có nội dung placeholder “Bắt đầu từ một khu vườn nhỏ” trong lúc các sensor cards có dữ liệu. Ghi nhận là bất nhất UI, không sửa vì yêu cầu không đổi source.
- Không kiểm thử quyền truy cập thiết bị từ một tài khoản khác trong Browser MCP; ownership được kiểm tra qua account/device SQL mapping và automated tests. Không xác minh vật lý bơm hoặc trạng thái firmware hiện đang nạp.

### Security, environment, verdict

- Credential ESP32 từng bị lộ vẫn **UNRESOLVED**; không xoay vòng credential/ACL trong task này. Người vận hành chấp nhận local demo với rủi ro internet-accessible được ghi rõ.
- Browser MCP snapshot đã hiện giá trị autofill của mật khẩu một tài khoản test trong tool output; báo cáo không chứa giá trị đó. Coi mật khẩu tài khoản test là đã lộ và đổi trước khi dùng lại. Đây không phải credential firmware nhưng là một security finding bổ sung.
- Không truy vấn `SmartFarmMiniDb` hay các database E2E cũ. Toàn bộ kiểm tra SQL ứng dụng chỉ dùng Fresh E2E; các SQL integration tests chạy trên fixture LocalDB riêng. Telemetry mới được Backend ghi tự nhiên vào Fresh E2E, còn QA chỉ dùng SELECT.
- **Demo telemetry-only: CONDITIONAL GO** — dùng Dashboard để xem telemetry với runtime command dispatch=false và không thao tác các điều khiển; credential risk vẫn tồn tại và chưa được xoay vòng.
- **Điều khiển bơm/relay: NO-GO** — lệnh operator tạo chưa có ACK/trạng thái thực thi vật lý; credential firmware chưa xoay vòng; firmware vật lý không được flash/kiểm chứng trong task này.
- Không thay đổi source/config/ACL/firmware; không migration, commit, push hoặc merge. Backend/Frontend E2E đang chạy để operator xem Dashboard.

