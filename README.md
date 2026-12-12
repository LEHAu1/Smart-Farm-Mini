# Smart Farm Mini — Hệ Thống Giám Sát & Tưới Cây Tự Động Thông Minh (IoT)

[![.NET 10](https://img.shields.io/badge/.NET-10.0-purple.svg)](https://dotnet.microsoft.com/)
[![React 19](https://img.shields.io/badge/React-19.0-blue.svg)](https://react.dev/)
[![Clean Architecture](https://img.shields.io/badge/Architecture-Clean%20Architecture-green.svg)](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

---

## 1. Giới thiệu dự án (Introduction)

**Smart Farm Mini** là giải pháp IoT ứng dụng thực tế nhằm giám sát các chỉ số sinh trưởng và tự động hóa quá trình tưới tiêu cho một chậu cây cảnh/cây trồng thông minh.

Dự án kết hợp giữa phần cứng nhúng biên (**ESP32** với cơ chế bảo vệ **Edge Safety**), truyền thông không đồng bộ (**MQTT**), nền tảng xử lý dữ liệu backend hiệu năng cao (**ASP.NET Core Web API**, **Entity Framework Core**, **SQL Server**), truyền thông thời gian thực (**SignalR**) và giao diện bảng điều khiển trực quan (**React + TypeScript**).

---

## 2. Mục tiêu hệ thống (System Objectives)

- **Giám sát liên tục:** Thu thập và phản ánh chính xác các thông số môi trường gồm độ ẩm đất, nhiệt độ & độ ẩm không khí, nhiệt độ nước và mực nước trong bình chứa.
- **Tự động hóa thông minh:** Thực hiện tưới nước tự động dựa trên quy tắc ngưỡng độ ẩm đất cài đặt trước (Soil Moisture Threshold & Target Moisture).
- **An toàn tại biên (Edge Safety First):** Đảm bảo an toàn phần cứng, ngăn ngừa cháy bơm và ngập úng ngay cả khi mất kết nối mạng Internet hoặc Backend gặp sự cố.
- **Phản hồi thời gian thực:** Cập nhật thông số cảm biến và trạng thái máy bơm lên Dashboard người dùng tức thời không cần reload trang qua SignalR.
- **Kiến trúc bền vững:** Áp dụng mô hình **Clean Architecture** và nguyên lý **SOLID**, tách biệt hoàn toàn giữa Domain Logic, Use Cases và Infrastructure.

---

## 3. Các tính năng chính (Planned Features)

### Bản demo phần cứng theo sơ đồ lắp hiện tại
- ESP32 DevKit V1, YL-38 + đầu dò YL-69 đọc analog ở GPIO34, DHT11 tại GPIO4, phao 2 dây tại GPIO27, relay 5V tại GPIO26 và bơm 5V.
- Đây là cấu hình demo khác với thiết kế mục tiêu bên dưới: YL-69 là đầu dò điện trở; sơ đồ chưa có DHT22, DS18B20 hoặc OLED. Vì vậy bản demo hiện chưa đo nhiệt độ nước và không đáp ứng đầy đủ các điều kiện tự động hóa dựa trên thiết kế mục tiêu.
- Sketch kiểm tra cảm biến nằm tại `firmware/esp32-controller/hardware-check/`. Project MQTT tại `firmware/esp32-controller/telemetry/` gửi DHT11 và trạng thái phao trong chế độ telemetry-only; firmware này không điều khiển relay/bơm. Xem `firmware/esp32-controller/README.md` và [hướng dẫn demo telemetry-only](docs/telemetry-only-demo.md) để biết phạm vi hiện tại trước khi build hoặc nạp.
- Hướng dẫn trình diễn telemetry-only, sơ đồ luồng, bảng ánh xạ sensor và giới hạn demo: [docs/telemetry-only-demo.md](docs/telemetry-only-demo.md). Tài liệu này mô tả riêng trạng thái demo, không thay đổi mục tiêu sản phẩm ở các phần bên dưới.

### 3.1 Giám sát cảm biến thời gian thực (Telemetry)
- Đo độ ẩm đất (%): Cảm biến điện dung chống ăn mòn (Capacitive Soil Moisture Sensor).
- Đo nhiệt độ (°C) và độ ẩm không khí (%): Cảm biến kỹ thuật số DHT22.
- Đo nhiệt độ nước tưới (°C): Cảm biến DS18B20 chống nước.
- Phát hiện mực nước bình tưới: Công tắc phao (Float Switch) báo hiệu trạng thái đủ/hết nước.

### 3.2 Điều khiển máy bơm (Pump Control)
- **Chế độ thủ công (Manual Mode):** Bật/tắt máy bơm trực tiếp từ Dashboard hoặc qua lệnh API khẩn cấp.
- **Chế độ tự động (Automatic Mode):** Kích hoạt tưới khi độ ẩm đất $\le$ ngưỡng tối thiểu và tự ngắt khi độ ẩm đạt ngưỡng mục tiêu.
- **Cơ chế ngắt an toàn:**
  - Chặn hoặc ngắt bơm tức thì khi bình cạn nước.
  - Chặn bơm khi nhiệt độ nước vượt quá giới hạn an toàn ($> 40^\circ\text{C}$).
  - Tự động ngắt khi thời gian bơm liên tục vượt quá thời gian cho phép (Pump Run Timeout Watchdog).
  - Lệnh dừng khẩn cấp (Emergency Stop).

### 3.3 Cảnh báo & Lịch sử (Alerts & Auditing)
- Backend có bộ đánh giá cảnh báo telemetry cho thiết bị offline, mực nước thấp và dữ liệu cũ của các cảm biến đang hỗ trợ; phân biệt xác nhận thủ công với điều kiện đã hồi phục.
- Bộ đánh giá cảnh báo và bộ tổng hợp lịch sử theo giờ mặc định tắt trong Development. Muốn bật một worker cần cả cờ opt-in Development và cờ riêng của worker; trước khi resolve repository, ứng dụng kiểm tra migration history cùng các bảng/cột/index vật lý cần thiết. Chỉ bật sau khi được phê duyệt vì chúng ghi thêm dữ liệu.
- Lưu trữ nhật ký các lần tưới: thời gian bắt đầu, kết thúc, thời lượng, độ ẩm trước và sau khi tưới, lượng nước ước tính tiêu thụ.
- Ghi vết hoạt động hệ thống qua System Logs.

### 3.4 Phân tích lịch sử cảm biến
- Trang `/sensors` dùng readings thô cho khoảng thời gian đến 7 ngày và dữ liệu tổng hợp theo giờ cho 30 ngày; API aggregate hỗ trợ tối đa 90 ngày.
- Giờ không có dữ liệu được giữ thành khoảng trống. WaterLevel là trạng thái nhị phân từ phao; giờ chứa cả 0 và 100 được biểu diễn là giờ có chuyển trạng thái chưa xác định thứ tự, không phải phần trăm mức nước trung bình.
- SoilMoisture tiếp tục hiển thị **Chưa hiệu chuẩn** khi không có số đo đã hiệu chuẩn; WaterTemperature chưa tích hợp phần cứng nên không được trình bày như số đo đang hoạt động.
- Trong Development, worker aggregation/cảnh báo mặc định tắt. Để chạy monitoring runtime đã opt-in, dùng profile `http-monitoring`:

  ```powershell
  dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http-monitoring
  ```

  Profile này bật aggregation và alert workers nhưng giữ command creation/dispatch tắt và không subscribe ACK. Profile `http`/`https` mặc định vẫn fail-closed. Worker cần schema guard thành công; không chạy migration tự động.

Sprint 4 closure đã xác minh profile này trên Development: health Ready, telemetry MQTT GrantedQoS1 và workers báo Enabled. Xem `.ai/SMARTFARM_SPRINT4_LIVE_ACTIVATION_REPORT.md` để biết giới hạn kiểm thử Browser sau restart.
- Frontend chỉ được trình bày SoilMoisture lịch sử từ mốc hiệu chuẩn trở đi khi đã xác nhận calibration. Sau khi có calibration thực nghiệm được phê duyệt, cấu hình `VITE_SOIL_MOISTURE_CALIBRATED=true` cùng `VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC` có timezone; không đặt mốc giả để làm hiện dữ liệu cũ.

### 3.5 Camera monitoring — software MVP
- Trang `/cameras` quản lý metadata camera theo owner; mỗi camera có thể gắn với một thiết bị cùng owner. Camera mới mặc định tắt.
- Backend chỉ cho dùng `providerKey` đã được operator cấu hình. Không nhận URL upstream hoặc camera credentials từ trình duyệt. ESP32-CAM HTTP/MJPEG chỉ được nối qua IP private được allowlist chính xác; không mở cổng camera ra Internet.
- Camera monitoring mặc định tắt bằng `CameraMonitoring:Enabled=false`. Provider list rỗng hoặc cấu hình không hợp lệ sẽ không mở kết nối. Upstream bearer token và allowlist thuộc User Secrets/biến môi trường, không lưu trong SQL hay DTO.
- Snapshot JPEG được lưu trong thư mục private ngoài web root; SQL chỉ lưu metadata. API kiểm tra owner, giới hạn kích thước/thời gian/kết nối; không tự xóa lịch sử khi đầy quota.
- Firmware tham chiếu cho ESP32-CAM AI-Thinker/OV2640 có build software, nhưng chưa xác minh board vật lý hoặc stream thật. Xem `firmware/esp32-camera/README.md`; mọi kiểm thử giả lập phải được đánh dấu là test provider.

### 3.6 Plant Doctor — local AI, thử nghiệm
- Plant Doctor là công cụ tham khảo, không xác nhận bệnh cây và không điều khiển tưới/bơm. Mặc định dùng Ollama loopback với `qwen3-vl:2b-instruct-q4_K_M`; không dùng API trả phí hay model cloud.
- Trên host kiểm thử RTX 3050 Laptop 6 GiB / 11.71 GiB RAM, có inference thật và browser flow trên ảnh Commons, nhưng semantic grounding **chưa đạt**. Model đã thêm mô tả cảnh không được ảnh chứng minh và citations chỉ được kiểm tra theo ID, chưa theo entailment. Không dùng đầu ra làm chẩn đoán nông học.
- Phase 8 hiện là **local-only acceptance candidate** trên database LocalDB dùng một lần. Không phải cấu hình production hoặc database đã được làm sạch cho demo công khai. Chi tiết, cách dựng và giới hạn: [Phase 8 local demo guide](docs/phase8-local-ai-demo.md).
- Bản kiểm thử dùng .NET SDK 10.0.405 cùng runtime 10.0.16 đã xác minh riêng; môi trường phát triển khác cần cài đúng .NET 10.0.16 runtime và Node.js theo `frontend/smartfarm-web/package.json`. Không thay đổi SDK toàn máy.

---

## 4. Kiến trúc tổng thể (Overall Architecture & Data Flow)

Hệ thống được thiết kế theo mô hình luồng dữ liệu IoT khép kín:

```mermaid
flowchart LR
    subgraph Edge["Phần cứng & Thiết bị ngoại vi"]
        Sensors["Cảm biến (Đất, DHT22, DS18B20, Phao)"] --> ESP32["ESP32 DevKit V1\n(Edge Safety Logic)"]
        ESP32 --> Pump["Relay & Máy bơm mini"]
    end

    subgraph Broker["Truyền thông IoT"]
        ESP32 <== MQTT (JSON Telemetry & Command) ==> EMQX["MQTT Broker\n(EMQX / Mosquitto)"]
    end

    subgraph Backend["Hệ thống Backend (Clean Architecture)"]
        EMQX <== Background Service ==> WebAPI["ASP.NET Core Web API\n(Controllers, Hubs, DI)"]
        WebAPI --> App["SmartFarm.Application\n(DTOs, Services, Rules)"]
        App --> Domain["SmartFarm.Domain\n(Entities, Enums, Logic)"]
        App <--> Infra["SmartFarm.Infrastructure\n(EF Core, MQTT, Repositories)"]
        Infra --> SQL[("SQL Server")]
    end

    subgraph Frontend["Giao diện người dùng"]
        WebAPI <== SignalR / REST API ==> Dashboard["React + TypeScript Dashboard\n(Realtime Monitor & Control)"]
    end
```

### Clean Architecture Layers (Tổ chức trong `backend/`)
1. **`SmartFarm.Domain`**: Chứa Core Entities, Enums, Value Objects, Domain Exceptions và Business Rules. Hoàn toàn độc lập, không phụ thuộc vào bất kỳ thư viện hoặc công nghệ cơ sở dữ liệu nào.
2. **`SmartFarm.Application`**: Chứa Use Cases, DTOs, Interface Contracts (Repositories, Services), Mappings và Validation Logic.
3. **`SmartFarm.Infrastructure`**: Hiện thực hóa các interface của Application: `SmartFarmDbContext`, EF Core Migrations, Repository implementations, MQTT Client Service, SignalR Notifier.
4. **`SmartFarm.WebAPI`**: Điểm đón nhận HTTP requests (REST Controllers), Middleware xử lý lỗi tập trung, SignalR Hubs, Health Checks và Dependency Injection Composition Root.
5. **`SmartFarm.UnitTests`**: Dự án kiểm thử tự động sử dụng xUnit và Moq, bao phủ Domain Rules, Validation và Application Services.

---

## 5. Công nghệ sử dụng (Technology Stack)

| Hạng mục | Công nghệ | Phiên bản / Chi tiết |
|---|---|---|
| **Backend Framework** | C# / ASP.NET Core Web API | .NET 10 |
| **Database & ORM** | Microsoft SQL Server | Entity Framework Core 10 |
| **IoT Protocol** | MQTT | MQTTnet / EMQX Broker |
| **Realtime Push** | SignalR Core | WebSocket / Long Polling Fallback |
| **Frontend** | React, TypeScript, Tailwind CSS | Vite / Node.js 20+ |
| **Testing** | xUnit, Moq, Coverlet | Unit & Integration Testing |
| **API Documentation** | OpenAPI / Swagger UI | RESTful API Contract |
| **Hardware / Firmware** | ESP32 (C++ / Arduino IDE / PlatformIO) | FreeRTOS, PubSubClient, OneWire |

---

## 6. Cấu trúc Repository (Repository Structure)

Cấu trúc repository được phân tách module rõ ràng, tinh gọn và sạch sẽ:

```text
Smart-Farm-Mini/
├── backend/                              # Toàn bộ mã nguồn Backend (.NET 10)
│   ├── Smart_Farm_Mini.slnx              # Solution file chính
│   ├── SmartFarm.Domain/                 # Clean Architecture: Domain Layer
│   ├── SmartFarm.Application/            # Clean Architecture: Application Layer
│   ├── SmartFarm.Infrastructure/         # Clean Architecture: Infrastructure Layer
│   ├── SmartFarm.WebAPI/                 # Clean Architecture: Presentation Layer (API)
│   ├── SmartFarm.UnitTests/              # Dự án kiểm thử tự động (xUnit + Moq)
│   └── README.md
├── frontend/                             # Toàn bộ mã nguồn giao diện người dùng
│   ├── smartfarm-web/                    # Dự án Web Dashboard (React 19 + TypeScript)
│   └── README.md
├── firmware/                             # Toàn bộ mã nguồn nhúng ESP32
│   ├── esp32-controller/                # ESP32 điều khiển cảm biến và relay máy bơm
│   ├── esp32-camera/                    # ESP32-CAM chụp ảnh & giám sát hình ảnh
│   └── README.md
├── database/                             # Scripts SQL DDL, sơ đồ thiết kế ERD
│   └── README.md
├── docs/                                 # Tài liệu kiến trúc và sơ đồ hệ thống
│   ├── architecture/
│   ├── diagrams/
│   └── README.md
├── .env.example                          # Mẫu cấu hình biến môi trường
├── .gitignore                            # Bộ quy tắc loại bỏ file rác & bí mật
└── README.md                             # Tài liệu hướng dẫn chính
```

---

## 7. Yêu cầu môi trường (Prerequisites)

Trước khi tiến hành cài đặt và chạy hệ thống, đảm bảo máy tính đã cài đặt các công cụ sau:
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (Kiểm tra bằng lệnh `dotnet --version` $\ge$ 10.0.x).
- [Node.js](https://nodejs.org/) (Phiên bản 24.x; tối thiểu 22.12.0).
- [Microsoft SQL Server](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (2019/2022 Local, Express hoặc Docker container).
- [Git](https://git-scm.com/) (Hỗ trợ Git Bash trên Windows).
- Một MQTT Broker nội bộ (Ví dụ: [EMQX](https://www.emqx.io/) hoặc [Mosquitto](https://mosquitto.org/)).

---

## 8. Hướng dẫn Clone Repository

Sử dụng terminal (ưu tiên Git Bash trên Windows):

```bash
# 1. Clone repository từ GitHub
git clone https://github.com/LEHAu1/Smart-Farm-Mini.git

# 2. Di chuyển vào thư mục dự án
cd Smart-Farm-Mini

# 3. Kiểm tra các nhánh và chuyển sang nhánh phát triển
git checkout develop
```

---

## 9. Hướng dẫn cấu hình môi trường (Environment Setup)

1. `.env.example` chỉ là mẫu tham khảo; ASP.NET Core không tự đọc file `.env`. Không lưu connection string hoặc JWT key thật trong `appsettings*.json`.
2. Đặt cấu hình local bằng .NET User Secrets (chạy từ thư mục gốc repository):
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=SmartFarmMiniDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True" --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj
   ```
   Tạo JWT key ngẫu nhiên tối thiểu 32 byte bằng PowerShell:
   ```powershell
   $secretBytes = New-Object byte[] 32
   [System.Security.Cryptography.RandomNumberGenerator]::Fill($secretBytes)
   $jwtKey = [Convert]::ToBase64String($secretBytes)
   dotnet user-secrets set "JwtSettings:SecretKey" "$jwtKey" --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj
   ```
   User Secrets được lưu ngoài repository và được ASP.NET Core nạp trong môi trường Development. Trong môi trường triển khai, đặt `ConnectionStrings__DefaultConnection` và `JwtSettings__SecretKey` qua secret store hoặc environment variables.
> [!WARNING]
> **Tuyệt đối không đưa chuỗi kết nối chứa mật khẩu thật hoặc khóa bí mật (Secret Key) vào các file được commit lên Git.**

### Cấu hình MQTT cho Development telemetry-only

`appsettings.Development.json` chứa các giá trị không bí mật cho EMQX Cloud và topic telemetry của `FARM-ESP32-001`. Backend MQTT password phải nằm riêng trong .NET User Secrets, không thêm vào `appsettings*.json`:

```powershell
dotnet user-secrets set "Mqtt:Password" "<EMQX backend password>" --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj
```

Trong Development, giữ `CommandQueue:CommandCreationEnabled=false`, `Mqtt:CommandDispatchEnabled=false` và `Mqtt:AcknowledgementTopicFilter` rỗng. `Mqtt:TelemetryTopicFilter` phải khớp topic telemetry thiết bị; `Mqtt:TelemetryDeviceCode` phải khớp `DeviceCode` đã đăng ký. Không dùng tài khoản Backend trên firmware.

> [!IMPORTANT]
> Backend Development dùng database trong `ConnectionStrings:DefaultConnection` và sẽ lưu telemetry mới vào database đó. Xác minh database đích trước khi bật MQTT. Backend không tự chạy migration khi khởi động; không dùng lệnh database update như một bước chạy ứng dụng thông thường.

---

## 10. Hướng dẫn chạy Backend (Web API)

### 10.1 Khôi phục gói thư viện và biên dịch
```bash
# Từ thư mục gốc repository: khôi phục dependencies và biên dịch
dotnet restore Smart_Farm_Mini.slnx
dotnet build Smart_Farm_Mini.slnx
```

### 10.2 Khởi chạy Web API
```bash
# Từ thư mục gốc repository; profile http đặt môi trường Development và cổng 5205
dotnet run --project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --launch-profile http
```

Sau khi khởi chạy thành công, ứng dụng sẽ lắng nghe tại các cổng mặc định:
- **HTTP:** `http://localhost:5205`
- **HTTPS:** `https://localhost:7272`
- **Tài liệu Swagger UI:** `http://localhost:5205/swagger`
- **Kiểm tra trạng thái hệ thống (Health Check):** `http://localhost:5205/health`

Trước khi mở Dashboard, kiểm tra `http://127.0.0.1:5205/health/ready`. Xác nhận đúng `databaseName`, MQTT broker `Connected`, telemetry topic chính xác, subscription được cấp QoS 0/1, `commandCreationEnabled=false`, `commandDispatchEnabled=false` và ACK subscription đang tắt. Không chia sẻ hoặc ghi toàn bộ cấu hình runtime vào log.

---

## 11. Hướng dẫn chạy kiểm thử tự động (Testing)

Dự án bao gồm bộ kiểm thử đơn vị tự động giúp kiểm tra tính toàn vẹn của logic nghiệp vụ:

```bash
# Di chuyển vào thư mục backend
cd backend

# Chạy toàn bộ Unit Tests trong solution
dotnet test SmartFarm.UnitTests/SmartFarm.UnitTests.csproj --verbosity normal
```

---

## 12. Chiến lược phân nhánh Git (Git Branching Strategy)

Dự án áp dụng mô hình phân nhánh chuẩn **Git Flow**:

```text
main (Production / Stable Releases)
  ▲
  │ (Merge qua Pull Request có review)
develop (Integration Branch)
  ▲
  ├── feature/backend-setup (Phát triển nền tảng Backend Sprint 1)
  ├── feature/database-schema (Thiết kế ERD & Migrations)
  └── feature/irrigation-control (Logic điều khiển máy bơm & MQTT)
```

- **`main`**: Nhánh chính thức, chứa mã nguồn ổn định nhất đã qua kiểm thử và sẵn sàng triển khai.
- **`develop`**: Nhánh tích hợp mã nguồn của tất cả các tính năng đang phát triển trong Sprint.
- **`feature/<tên-tính-năng>`**: Nhánh tạo từ `develop` để thực hiện từng User Story / Issue cụ thể. Khi hoàn thành sẽ tạo Pull Request về `develop`.
- **`hotfix/<tên-lỗi>`**: Nhánh xử lý sự cố khẩn cấp xuất phát trực tiếp từ `main`.

---

## 13. Quy trình tạo Pull Request (Pull Request Workflow)

Để duy trì chất lượng mã nguồn cao và nhất quán trong toàn đội ngũ, mọi thành viên tuân thủ quy trình sau:

1. **Chuẩn bị trước khi tạo PR:**
   - Đảm bảo nhánh làm việc đã đồng bộ với nhánh cha (`git pull origin develop`).
   - Mã nguồn phải biên dịch thành công không có lỗi (`dotnet build Smart_Farm_Mini.slnx`).
   - Toàn bộ unit tests hiện có phải vượt qua 100% (`dotnet test`).
   - Không chứa commit rác, không commit secret hay file cấu hình cá nhân.

2. **Quy chuẩn thông điệp Commit (Conventional Commits):**
   - `feat: <nội dung>`: Bổ sung tính năng mới.
   - `fix: <nội dung>`: Sửa lỗi trong mã nguồn.
   - `refactor: <nội dung>`: Tái cấu trúc mã nguồn không đổi hành vi.
   - `test: <nội dung>`: Thêm mới hoặc cập nhật unit tests.
   - `docs: <nội dung>`: Cập nhật tài liệu kỹ thuật hoặc README.
   - `chore: <nội dung>`: Cập nhật cấu hình build, dependencies.

3. **Mẫu mô tả Pull Request (PR Description Template):**
   ```markdown
   ## 📌 Mục tiêu PR
   Mô tả ngắn gọn mục đích và User Story / Issue liên quan (ví dụ: Fixes #1, #2).

   ## 🛠️ Thay đổi chính
   - Tái cấu trúc thư mục repo tinh gọn (backend/, frontend/, firmware/, database/, docs/).
   - Cấu hình ASP.NET Core Web API, Swagger UI và Health Check (GET /health).
   - Chuẩn hóa Domain Layer (Entities, Enums, Constants, Exceptions).

   ## 🧪 Bằng chứng kiểm thử (Verification)
   - [x] Đã chạy `dotnet build Smart_Farm_Mini.slnx` thành công 100%.
   - [x] Endpoint `GET /health` trả về HTTP 200 {"status":"Healthy"}.
   - [x] Swagger UI hiển thị đầy đủ tài liệu API tại `/swagger`.
   ```

4. **Review & Merge:**
   - Yêu cầu tối thiểu 1 Technical Lead hoặc Senior Peer Review phê duyệt.
   - Sử dụng cơ chế **Squash and Merge** hoặc **Rebase and Merge** vào `develop` để giữ lịch sử Git tinh gọn.

---

## 15. Giao diện 3D Glassmorphism & Cấu hình Cảnh nền

Hệ thống giao diện người dùng được nâng cấp lên chuẩn thiết kế **Kính trong suốt thế hệ mới (Crystal-clear 3D Glassmorphism)** kết hợp thế giới thiên nhiên sống động 3D (ThreeUI Sylva) và cây đại diện tương tác (Three.js WebGL procedural plant):

### 15.1 Cách cài đặt và khởi chạy Frontend
```bash
# Từ thư mục gốc repository
cd frontend/smartfarm-web

# Cài đặt thư viện phụ thuộc
npm ci

# Khởi chạy máy chủ phát triển (Vite)
npm run dev -- --strictPort

# Kiểm tra chất lượng và build production
npm run typecheck
npm test
npm run build
```

Frontend Development đọc `VITE_API_BASE_URL` từ `.env.local`; đặt giá trị thành `http://localhost:5205` và không commit file này. Không bật `VITE_E2E_MODE` hoặc `VITE_CONTROL_DISABLED` cho luồng Development thông thường. Các Fresh E2E launcher dùng Backend/database/cổng riêng (5206) và chỉ dành cho E2E.

### 15.2 Cấu hình Cảnh nền 3D (`design-tokens-3d.css`)
Hệ thống token 3D được khai báo tập trung duy nhất tại `frontend/smartfarm-web/src/styles/design-tokens-3d.css`:
- **Chế độ kính trong vắt (Crystal-clear):**
  - `--glass-blur: 0px` (loại bỏ hoàn toàn lớp mờ tán xạ che khuất cảnh nền).
  - `--glass-saturate: 115%` (tăng độ rực rỡ và sức sống của cảnh vật phía sau kính).
  - `--glass-alpha-card`: `0.05` ở Dark Mode và `0.08` ở Light Mode (thẻ siêu trong suốt).
  - Khối 3D được định hình bằng viền gradient sáng 1px (`border-top-color`), inner highlight, bóng đổ đa tầng và rim-light mép dưới.
- **Biến thể cảnh 3D mặc định:**
  - **Dashboard:** Khóa mặc định variant `living-green` (xanh thiên nhiên tươi mát).
  - **Trang Xác thực (Login / Register):** Sử dụng variant `sequoia-mist` (xanh ngọc sương mù) kết hợp tia sáng bình minh nhẹ (dawn god-rays) và cây 3D tăng trưởng theo tiến độ hợp lệ của form.

### 15.3 Cách bật Chế độ Debug Cảnh 3D & Kính
Ở chế độ vận hành thông thường, thanh công cụ điều chỉnh trực tiếp và route xem trước được ẩn an toàn. Để bật thanh điều khiển debug:
1. **Qua URL Parameter:** Thêm `?debug=1` vào thanh địa chỉ trình duyệt:
   - `http://localhost:5173/dashboard?debug=1`
   - `http://localhost:5173/preview-sylva?debug=1` (xem riêng cảnh 3D)
2. **Qua Biến môi trường:** Thêm `VITE_DEBUG_3D=true` vào tệp `.env` của frontend.
3. **Qua Browser Console:** Mở Console (F12) và nhập:
   ```javascript
   localStorage.setItem('smartfarm_debug_3d', 'true');
   location.reload();
   ```
   *(Để tắt: `localStorage.removeItem('smartfarm_debug_3d'); location.reload();`)*

---

## 16. Đội ngũ phát triển (Authors & Contributors)

Dự án được xây dựng và duy trì bởi nhóm kỹ sư **Smart Farm Mini Team**. Mọi đóng góp xin vui lòng gửi qua GitHub Pull Request.

## CI và quy trình đóng góp

Xem [CONTRIBUTING.md](CONTRIBUTING.md) để biết quy trình review, merge và cách bật bảo vệ nhánh. Workflow CI kiểm tra frontend/backend trên mỗi PR. Bằng chứng local: [issue #9](docs/testing/issue-9-ci.md).
