# Kịch bản thuyết trình Smart Farm Mini — 7 phút

**Bản review:** dùng cùng `docs/phase5-presentation.html`. Thay các trường học thuật `[ ... ]` theo mẫu trường; không tự điền dữ liệu cá nhân. Các ảnh Browser MCP trong bộ slide là synthetic/dry-run. Trang plant local hiển thị ảnh thực vật do AI tạo và lưu cục bộ; ảnh không phải ảnh chụp, không phải footage ESP32-CAM. Không tuyên bố Screen Capture Browser acceptance hoặc camera vật lý đã PASS.

| Slide | Thời lượng | Mục tiêu |
|---|---:|---|
| 1. Tiêu đề và phạm vi | 0:30 | Giới thiệu hệ thống và nêu sớm ranh giới demo |
| 2. Bài toán | 0:35 | Vì sao cần giám sát và các cảm biến có bằng chứng |
| 3. Kiến trúc | 0:45 | Thiết bị → MQTT → API → SQL → React/SignalR |
| 4. Telemetry | 0:50 | Contract, persistence, realtime; giới hạn PUBACK |
| 5. Browser acceptance | 0:55 | Luồng auth/UI fixture, ghi rõ synthetic |
| 6. Cảnh báo và quyền sở hữu | 0:40 | Owner isolation, alert workflow |
| 7. Camera và tưới | 0:45 | Provider fixture và ảnh demo local; Browser native Screen Capture acceptance BLOCKED, hardware deferred |
| 8. Kiểm thử và migration | 0:50 | Test evidence theo revision; migrations #8–#12 rehearsal trên clone, live DB chưa đổi |
| 9. Kết luận và giới hạn | 1:10 | Kết quả có bằng chứng, việc còn pending và NO-GO actuator |
| **Tổng** | **7:00** |  |

## Lời thoại

### Slide 1 — Tiêu đề và phạm vi (0:30)

“Em xin trình bày Smart Farm Mini, một hệ thống IoT tập trung vào thu thập và giám sát telemetry. Phần trình bày phân biệt rõ kiểm thử software, dữ liệu synthetic và kiểm thử phần cứng. Điều khiển bơm và relay vật lý hiện vẫn NO-GO.”

### Slide 2 — Bài toán (0:35)

“Người vận hành cần xem trạng thái môi trường và phát hiện thiết bị mất kết nối mà không phải kiểm tra thủ công liên tục. Phạm vi có bằng chứng gồm nhiệt độ, độ ẩm không khí và trạng thái phao. SoilMoisture chưa có hiệu chuẩn đất thực nghiệm; WaterTemperature chưa tích hợp.”

### Slide 3 — Kiến trúc (0:45)

“ESP32 gửi telemetry qua MQTT. Backend kiểm tra thiết bị và payload, lưu dữ liệu bằng EF Core vào SQL Server, sau đó cung cấp API và cập nhật giao diện qua SignalR. UI chạy bằng React. Camera là luồng tách biệt. Local plant illustration chỉ là nội dung demo do trình duyệt chia sẻ, không được đưa vào luồng telemetry.”

### Slide 4 — Telemetry (0:50)

“Thông điệp có device identity, message ID, sensor type, giá trị, đơn vị và thời điểm UTC. Backend lưu reading để Dashboard và lịch sử truy vấn. Checkpoint HIL trước đây xác nhận dữ liệu DHT11 và phao đi qua hệ thống. PUBACK chỉ cho biết broker nhận message; nó không chứng minh relay hoặc bơm đã hoạt động.”

### Slide 5 — Browser acceptance (0:55)

“Các ảnh trong slide này là fixture synthetic, được dùng để kiểm tra giao diện và phân quyền, không phải dữ liệu sensor trực tiếp. Browser acceptance trước đây đã kiểm tra các luồng UI trong fixture cô lập. Khi trình diễn, em sẽ đọc đúng nhãn synthetic và không đồng nhất ảnh này với HIL.”

### Slide 6 — Cảnh báo và quyền sở hữu (0:40)

“Alerts được lọc và xử lý trong phạm vi tài khoản. Kiểm thử owner isolation xác nhận dữ liệu người dùng được phân tách. Các trạng thái cảnh báo là dữ liệu ứng dụng; không phải xác nhận một hành động vật lý.”

### Slide 7 — Camera và tưới (0:45)

“Camera provider fixture có bằng chứng UI synthetic. Trang plant local dùng ảnh AI-generated cục bộ, bộ chọn ảnh, đồng hồ và chế độ toàn màn hình; không gọi mạng và không chứa telemetry. Nó được gắn nhãn rõ là không phải footage ESP32-CAM. Luồng browser Screen Capture/upload còn chờ QA/Browser. ESP32-CAM vật lý được hoãn. Tưới chỉ trình bày ở chế độ dry-run; không có lệnh thật.”

### Slide 8 — Kiểm thử và migration (0:50)

“Các con số test được gắn với revision và loại kiểm thử cụ thể; không gộp kết quả unit test, fixture, Browser synthetic và HIL. Source hiện có 12 EF migrations. Migration #8 đến #12 đã được rehearsal thành công trên một clone disposable, có 12 history records và DBCC PASS. Không áp dụng lên database live.”

### Slide 9 — Kết luận và giới hạn (1:10)

“Dự án có đường telemetry và dashboard với các checkpoint phần mềm và HIL lịch sử được ghi nhận. Các giới hạn còn lại là hiệu chuẩn độ ẩm đất, WaterTemperature, xác minh browser Screen Capture, camera vật lý và migration mới nhất. Tôi sẽ không trình bày ảnh synthetic như dữ liệu thật, cũng không kết luận bơm hoạt động từ PUBACK. Điều khiển actuator giữ NO-GO. Các bước tiếp theo cần hoàn tất kiểm chứng tương ứng trước khi mở rộng phạm vi.”
