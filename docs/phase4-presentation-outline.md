# Smart Farm Mini — Dàn ý thuyết trình học thuật

> Thời lượng mục tiêu: 7 phút. Dàn ý dựa trên `docs/project-report-draft.md`, `docs/demo-submission-checklist.md` và bằng chứng Phase 3. Không điền danh tính sinh viên/trường khi chưa được cung cấp. Không trình bày ảnh synthetic hoặc dry-run như kết quả phần cứng.

## Slide 1 — Đề tài và mục tiêu (0:30)

- Smart Farm Mini: nền tảng giám sát IoT cho vườn quy mô nhỏ.
- Mục tiêu: thu thập telemetry, lưu lịch sử, hiển thị realtime, phân quyền người dùng và theo dõi cảnh báo.
- Điền tên trường, học phần, giảng viên, sinh viên theo mẫu chính thức trước buổi bảo vệ.

**Lời thoại:** “Đề tài tập trung vào một đường giám sát có thể kiểm chứng: thiết bị gửi dữ liệu, backend kiểm tra và lưu dữ liệu, giao diện hiển thị trạng thái cùng lịch sử. Phần điều khiển bơm và relay chưa được nghiệm thu nên không nằm trong kết quả demo.”

## Slide 2 — Bài toán và phạm vi (0:35)

- Theo dõi nhiệt độ, độ ẩm không khí và trạng thái phao.
- Phát hiện dữ liệu cũ/thiết bị offline; xem lịch sử, tổng hợp và cảnh báo.
- SoilMoisture hiện là ADC thô, chưa hiệu chuẩn theo mẫu đất; WaterTemperature chưa tích hợp.

**Lời thoại:** “Hệ thống giải quyết việc quan sát điều kiện môi trường và tình trạng kết nối. Phạm vi đã xác minh gồm các cảm biến có bằng chứng HIL trước đây. Độ ẩm đất mới ở mức ADC thô, vì chưa có bộ mẫu khô và ẩm đại diện để xác lập hiệu chuẩn.”

## Slide 3 — Kiến trúc hệ thống (0:45)

- ESP32 → MQTT broker → ASP.NET Core Web API → SQL Server.
- REST phục vụ truy vấn; SignalR cập nhật client.
- React/TypeScript cung cấp Dashboard, Sensors, Alerts và các màn hình quản trị.
- Hiển thị sơ đồ kiến trúc từ draft; phân biệt camera synthetic provider với thiết bị thật.

**Lời thoại:** “Firmware gửi telemetry lên broker. Web API kiểm tra contract, lưu bản ghi bằng EF Core và cung cấp dữ liệu qua REST; SignalR đẩy các thay đổi tới trình duyệt. Giao diện được triển khai bằng React. Đây là sơ đồ luồng phần mềm; nó không khẳng định toàn bộ thiết bị ngoại vi đã được nghiệm thu.”

## Slide 4 — Thiết bị, MQTT và dữ liệu (0:50)

- Topic telemetry: `smartfarm/device/{deviceCode}/telemetry`.
- Các trường chính gồm message ID, loại cảm biến, giá trị, đơn vị và thời gian UTC.
- Backend lưu SensorReadings, lọc trùng theo contract và quản lý trạng thái online/offline.
- MQTT QoS/PUBACK chỉ chứng minh giao nhận ở tầng broker, không chứng minh hoạt động phần cứng.

**Lời thoại:** “Mỗi thông điệp gắn với mã thiết bị, loại cảm biến và thời gian UTC. Backend chịu trách nhiệm xác thực và lưu dữ liệu. Các checkpoint HIL trước đây đã xác nhận đường telemetry của nhiệt độ, độ ẩm và phao; Phase 3 không kết nối MQTT và không tạo telemetry phần cứng mới.”

## Slide 5 — Giao diện và kiểm thử trình duyệt (0:55)

- Dashboard: trạng thái thiết bị, reading gần nhất và thời điểm cập nhật.
- Sensors: lịch sử, biểu đồ và thống kê; WaterLevel trình bày dạng nhị phân.
- Phase 3 Browser MCP đã kiểm tra đăng ký/đăng nhập, refresh, logout, protected route và owner isolation trên DB disposable.
- Dữ liệu trong ảnh Phase 3 là **synthetic fixture**, thiết bị hiển thị offline/stale.

**Lời thoại:** “Trong Phase 3, Browser MCP kiểm tra luồng tài khoản, phân quyền và cách giao diện trình bày dữ liệu. Các reading được seed vào database disposable để kiểm tra biểu đồ và persistence, không đi từ cảm biến. Vì vậy ảnh minh họa được ghi nhãn synthetic, còn realtime sensor acceptance dựa trên checkpoint HIL trước đó.”

**Ảnh gợi ý:** [Dashboard synthetic](phase3-evidence/dashboard-synthetic-fixture.jpg), [Sensors synthetic](phase3-evidence/sensors-synthetic-fixture.jpg).

## Slide 6 — Cảnh báo và phân quyền (0:40)

- Alerts có trạng thái unresolved/resolved và thao tác xử lý qua giao diện.
- Phase 3 dùng một cảnh báo synthetic trong fixture, sau đó resolve bằng UI.
- Kiểm tra truy cập giữa hai tài khoản; dữ liệu của tài khoản khác không được trả về.

**Lời thoại:** “Phần cảnh báo được kiểm tra cả hiển thị và thao tác resolve trong môi trường cô lập. Cảnh báo này được đánh dấu synthetic. Hai tài khoản test cũng được dùng để xác minh giới hạn quyền sở hữu thiết bị và tài nguyên.”

## Slide 7 — Camera software và tưới an toàn (0:45)

- Camera UI/backend hỗ trợ snapshot/preview với test provider; ảnh và stream một frame là **synthetic**, không phải camera vật lý hay luồng liên tục.
- Irrigation chỉ trình bày dry-run; không tạo DeviceCommand.
- `CommandCreationEnabled=false`, `CommandDispatchEnabled=false`; không có thao tác relay/bơm.

**Lời thoại:** “Camera trong ảnh này dùng provider kiểm thử và phải được hiểu là synthetic. Phần tưới chỉ đánh giá rule ở chế độ dry-run; giao diện báo không tạo command. Các cờ tạo và dispatch lệnh vẫn tắt, vì vậy không có yêu cầu nào tới máy bơm.”

**Ảnh gợi ý:** [Camera test provider](phase3-evidence/camera-synthetic-test-provider.jpg), [Irrigation dry-run](phase3-evidence/irrigation-dry-run-only.jpg).

## Slide 8 — Kiểm thử và kết quả (0:50)

- Backend/SQL disposable: 346/346 PASS; kiểm tra upgrade migration #8→#11 trên fixture.
- Frontend: 146/146 PASS; typecheck/build PASS.
- Firmware telemetry: PlatformIO build-only PASS; không flash.
- Live database không được kiểm tra/di trú trong Phase 3.

**Lời thoại:** “Bộ regression backend cùng SQL fixture đạt 346 trên 346; frontend đạt 146 trên 146, typecheck và build cũng đạt. Upgrade migration được chạy trong fixture disposable có dữ liệu kiểm tra bảo toàn. Không dùng kết quả này để kết luận database dùng chung đã được di trú. Firmware chỉ được build, không nạp lên board.”

## Slide 9 — Giới hạn, demo dự phòng và hướng tiếp theo (1:10)

- Camera vật lý chưa xác minh; soil calibration còn thiếu tối thiểu 30 mẫu khô và 30 mẫu đất ẩm ổn định.
- WaterTemperature chưa tích hợp; host executable test cho actuator safety core chưa chạy; GPIO adapter/command integration còn thiếu.
- Live DB activation chưa kiểm tra trong Phase 3.
- `ACTUATOR_CONTROL: NO-GO`.
- Nếu broker/ESP32 không sẵn sàng: dùng ảnh Phase 3 có nhãn synthetic/dry-run; trình bày kiến trúc, API/test results và HIL lịch sử như các checkpoint riêng. Không gọi fixture là dữ liệu live.

**Lời thoại:** “Các giới hạn chính là camera vật lý chưa thử, YL-69 chưa hiệu chuẩn, và phần điều khiển vật lý chưa đủ adapter cùng kiểm thử an toàn. Nếu kết nối tại buổi demo gặp sự cố, tôi sẽ dùng screenshot fixture đã ghi nhãn, giải thích đây là bằng chứng UI/software, rồi trình bày riêng kết quả HIL trước đây. Không tạo dữ liệu giả làm telemetry live và không bật bơm hoặc relay. Kết luận là hệ thống có thể trình diễn monitoring phần mềm có điều kiện; actuator vẫn NO-GO.”

## Lộ trình demo trực tiếp — dự phòng

1. Kiểm tra health/backend identity và các cờ điều khiển trước khi mở giao diện.
2. Nếu ESP32 online, quan sát một chu kỳ telemetry tự nhiên và đối chiếu timestamp qua UI/API/SQL chỉ trong môi trường đã được phép.
3. Nếu broker hoặc thiết bị offline, chuyển sang slide 5–7 và dùng bốn ảnh synthetic/dry-run ở trên; giữ nguyên nhãn trong khung hình và lời nói.
4. Trình bày test summary và giới hạn. Không publish MQTT command, không flash thiết bị trong lúc demo, không thao tác relay/bơm.

## Ghi chú trước khi nộp

- Điền thông tin học thuật và trích dẫn theo yêu cầu trường; hiện chưa có dữ liệu để điền.
- Render Mermaid và kiểm tra slide/PDF trên template chính thức.
- Gắn revision, môi trường và ngày cho từng evidence; không gộp kết quả Phase 3 synthetic với HIL lịch sử.
- Chỉ thêm sơ đồ dây thực tế sau khi pinout/wiring được xác minh; không vẽ relay/pump như đã tích hợp.
