# Smart Farm Mini — Hướng dẫn chuẩn bị kiểm thử phần cứng

**Cập nhật:** 07/12/2026
**Phạm vi:** ESP32-CAM/OV2640, YL-69, ESP32 telemetry, relay safety.
**Tình trạng:** hướng dẫn chuẩn bị; chưa upload, publish MQTT, kích relay/bơm hoặc kiểm chứng phần cứng.

## 1. Đối chiếu firmware hiện tại

| Thành phần | Đã xác nhận trong source | Chưa xác minh |
|---|---|---|
| Camera | `firmware/esp32-camera`; PlatformIO env `ai_thinker_esp32cam`, board `esp32cam`, Arduino, monitor 115200; tham chiếu AI Thinker + OV2640. | Board revision, COM, IP/Wi-Fi/token và camera thực tế. |
| Camera HTTP | Port 80; `GET /health`, `/snapshot.jpg`, `/stream`; Bearer cho snapshot/stream; stream mặc định 60s, chặn tối đa 120s. | JPEG/MJPEG/auth và Browser/owner-scoped E2E trên camera thật. |
| Sensor node | `firmware/esp32-controller/telemetry`; env `esp32dev`; DHT11 GPIO4, float GPIO27, YL-69 AO GPIO34; sample 10s, ADC trung bình 8 lần, độ phân giải 12-bit. | Wiring/điện áp board thực tế. |
| Soil | Config example dùng endpoint ADC sentinel không hợp lệ; firmware log raw và không publish phần trăm. Endpoint hợp lệ phải khác nhau và trong 0–4095. | 30+ mẫu đất khô và 30+ mẫu đất ẩm; calibration chưa có. |
| Actuator | Firmware hiện không khai báo relay GPIO hay thực thi pump. Command mode vẫn từ chối action và trả `Failed`; TelemetryOnly=true thì không subscribe command/không ACK. | Boot-OFF, STOP priority, local max-runtime, water gate, mất mạng và relay polarity. |

**Build evidence có sẵn:** `.ai/SMARTFARM_SPRINT5_CAMERA_SOFTWARE_REPORT.md` ghi camera PlatformIO build và independent build PASS; controller README ghi `pio run` PASS trước đây. Trong phiên kiểm tra này `pio`/`platformio` không có trong PATH, nên không chạy lại build. Build không chứng minh board thực hoạt động.

## 2. Nhận diện board và COM trên Windows

1. Mở Device Manager → **Ports (COM & LPT)**; ghi nhận cổng xuất hiện khi cắm adapter. Rút/cắm lại để đối chiếu, không đoán COM.
2. PowerShell:

```powershell
Get-CimInstance Win32_SerialPort |
  Select-Object DeviceID, Name, PNPDeviceID |
  Format-Table -AutoSize
pio device list
```

3. Xác nhận module AI Thinker ESP32-CAM + OV2640 và pinout theo nhãn/nhà sản xuất. ESP32-CAM cần nguồn 5 V ổn định đủ dòng peak; không lấy nguồn board từ chân 3.3 V USB-serial. Tắt nguồn trước khi thay dây.

## 3. ESP32-CAM build và flash có điều kiện

Từ PowerShell tại repository:

```powershell
Set-Location 'D:\GitHub\Smart Farm mini\Smart-Farm-Mini\firmware\esp32-camera'
if (Test-Path .\include\camera_secrets.h) {
  throw 'Local camera config already exists; do not overwrite it.'
}
Copy-Item .\include\camera_secrets.example.h .\include\camera_secrets.h
```

Tự điền Wi-Fi/token trong local ignored file; không đưa giá trị vào terminal command, log, chat hoặc report. Token phải dài ít nhất 32 ký tự. Camera dùng HTTP, chỉ dùng LAN tin cậy; không mở port forwarding/public IP. Backend phải pin private IP cụ thể và lưu token trong secret store.

Build-only:

```powershell
pio run -e ai_thinker_esp32cam
```

**Không chạy upload nếu chưa có phê duyệt flash riêng và xác nhận board/COM.** Sau khi được duyệt, lệnh dự kiến:

```powershell
pio run -e ai_thinker_esp32cam -t upload --upload-port COM5
```

Thông thường USB-serial: GND chung, TX→U0R, RX→U0T; GPIO0→GND khi reset/upload. Không đấu/rút khi đang cấp nguồn; sau upload tháo jumper GPIO0-GND rồi reset. Dừng nếu board revision/pinout khác, nóng hoặc nguồn không ổn định.

Serial monitor:

```powershell
pio device monitor -p COM5 -b 115200
```

Thay COM5 bằng cổng đã nhận diện. Không capture token, Authorization header hay dữ liệu cá nhân.

## 4. Camera LAN acceptance

Chỉ làm sau khi flash được duyệt và board đã boot. Dùng IP private hiện thời, không đưa endpoint ra Internet.

```powershell
$cameraIp = '192.168.1.50' # thay bằng IP private thực tế
Test-NetConnection $cameraIp -Port 80
Invoke-WebRequest -UseBasicParsing -Uri "http://$cameraIp/health" -TimeoutSec 5 |
  Select-Object StatusCode, ContentType, Content
```

`/health` không cần token; kỳ vọng 200 JSON với `ready`, `wifiConnected`, `cameraReady`; có thể 503 nếu Wi-Fi/camera chưa sẵn sàng. Với config placeholder, server không khởi tạo.

Không token phải trả 401 (PowerShell 5.1):

```powershell
$unauthorizedStatus = 0
try {
  $null = Invoke-WebRequest -UseBasicParsing -Uri "http://$cameraIp/snapshot.jpg" -TimeoutSec 10
} catch {
  if ($_.Exception.Response) { $unauthorizedStatus = [int]$_.Exception.Response.StatusCode }
}
if ($unauthorizedStatus -ne 401) { throw "Expected HTTP 401; got $unauthorizedStatus." }
```

Tokenized snapshot: nhập token qua secure prompt, không echo; nội dung chỉ ghi vào TEMP. API trả `image/jpeg`, tối đa 256 KiB.

```powershell
$secure = Read-Host 'Camera bearer token' -AsSecureString
$ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
  $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)
  $request = [System.Net.HttpWebRequest]::Create("http://$cameraIp/snapshot.jpg")
  $request.Method = 'GET'
  $request.Timeout = 10000
  $request.Headers.Add('Authorization', "Bearer $plain")
  $response = [System.Net.HttpWebResponse]$request.GetResponse()
  try {
    if ($response.StatusCode -ne [System.Net.HttpStatusCode]::OK -or $response.ContentType -notmatch '^image/jpeg') {
      throw 'Snapshot status/content type is not the expected JPEG response.'
    }
    $path = Join-Path $env:TEMP 'smartfarm-camera-check.jpg'
    $input = $response.GetResponseStream()
    $output = [System.IO.File]::Create($path)
    try { $input.CopyTo($output) } finally { $output.Dispose(); $input.Dispose() }
    $bytes = (Get-Item $path).Length
    if ($bytes -gt 256KB) { throw 'Snapshot exceeded 256 KiB.' }
    [pscustomobject]@{ Status=$response.StatusCode; ContentType=$response.ContentType; Bytes=$bytes }
  } finally { $response.Dispose() }
} finally {
  if ($ptr -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
  Remove-Variable plain, secure -ErrorAction SilentlyContinue
}
```

Kỳ vọng: không token 401; ảnh sẵn sàng 200; camera unavailable 503; frame quá lớn 413. Xóa JPEG khỏi TEMP sau khi lưu evidence phù hợp. `/stream` trả `multipart/x-mixed-replace; boundary=frame`, chunked; mặc định dừng sau 60s, tối đa 120s. Kiểm tra stream cancellation/reconnect qua Backend riêng và xác minh port không public.

## 5. YL-69 raw ADC và calibration

### An toàn

- Đối chiếu board/module datasheet. AO GPIO34 không được vượt dải input board (tối đa 3.3 V); phải xác minh mass chung. Không rõ điện áp thì không nối AO.
- Không để nước lên PCB và không nhúng đầu dò trực tiếp vào nước làm mốc đất ẩm.
- Giữ cùng probe, đất, độ sâu, độ nén và nguồn giữa hai trạng thái.

### Thu thập mẫu

Firmware lấy trung bình 8 ADC conversions; sample mỗi 10 giây, nên 30+ giá trị mỗi trạng thái mất khoảng 5 phút. `TelemetryOnly=true` ngăn command/ACK nhưng vẫn có thể publish telemetry khi Wi-Fi/MQTT kết nối. Nếu không muốn MQTT traffic, dùng AP cô lập không có route broker/Internet.

1. Với firmware telemetry hiện có, mở Serial Monitor 115200.
2. Đặt đầu dò vào đất đại diện trạng thái khô, chờ ổn định; ghi 30+ dòng `YL-69 raw ADC diagnostic`.
3. Đặt đầu dò vào mẫu đất ẩm có kiểm soát, giữ nguyên độ sâu/cách nén, không làm ướt mạch; ghi thêm 30+ dòng.
4. Tính min/median/max và độ chồng lấp hai nhóm. Nếu spread lớn, overlap hoặc endpoints không tách biệt: dừng, kết luận không đủ dữ liệu.
5. Lưu CSV cục bộ: `condition,sample_index,recorded_at_local,adc_average,soil_type,probe_depth_cm,notes`. Không thêm SSID, token hoặc camera IP.
6. Chỉ sau operator review/approval mới nhập hai số đo thực vào ignored `include/config.h`; không dùng giá trị ví dụ hoặc tự đặt ngưỡng.
7. Chỉ bật frontend calibration flag/effective timestamp sau khi hiệu chuẩn và telemetry đã được xác minh.

## 6. Sensor ESP32 build-only

Không mở/đọc/ghi đè local ignored `include/config.h`; kiểm tra ignore bằng:

```powershell
Set-Location 'D:\GitHub\Smart Farm mini\Smart-Farm-Mini\firmware\esp32-controller\telemetry'
git check-ignore include/config.h
pio run -e esp32dev
```

Config example mặc định `TelemetryOnly=true`, TLS=true và port 8883 nhưng host mẫu là broker public. Không dùng giá trị đó để suy ra EMQX Cloud config; local header cần DeviceCode đã đăng ký, principal riêng, host/CA đúng deployment và secret cục bộ. Soil endpoints mặc định invalid nên không có phần trăm.

**Upload chưa được thực hiện; cần phê duyệt flash riêng:**

```powershell
pio run -e esp32dev -t upload --upload-port COM5
pio device monitor -p COM5 -b 115200
```

Kỳ vọng telemetry: DHT11 `AirTemperature`/`AirHumidity`; float `WaterLevel` nhị phân 0/100; YL-69 raw diagnostic khi chưa calibrate. QoS 1 publish acknowledgment mới xóa item khỏi queue RAM; queue capacity 4 và pending data mất sau reset. Serial acknowledgment không chứng minh SQL/Dashboard persistence.

## 7. Relay/pump: blocker firmware hiện tại

Firmware không có relay GPIO/actuator output. Parser source có expiry mặc định 10 phút, future clock skew 60 giây và NVS dedup ledger 32 entries; tuy nhiên command mode vẫn từ chối action với `Failed`. `TelemetryOnly=true` thì không subscribe command và không publish ACK. Vì vậy **chưa có bench procedure hợp lệ để điều khiển relay trên firmware này**. Không nối relay vào ESP32 hoặc pump; không có bằng chứng boot/reset OFF, STOP priority, local maximum runtime, water-level edge gate hay network-loss behavior.

Sau khi actuator firmware được implement/review và có approval bench riêng, chỉ bắt đầu với pump ngắt vật lý, isolated low-voltage relay setup, không điện lưới hở:

- Reset/boot/brownout giữ output OFF.
- Expiry/UTC invalid bị từ chối trước output.
- Duplicate command ID không execute lần hai, kể cả sau reset.
- STOP ưu tiên; START/retry cũ không ghi đè STOP.
- Local maximum runtime tắt output khi mất network/backend.
- WaterLevel thấp, thiếu, invalid hoặc stale chặn START.
- Offline/stale data, late/lost ACK, reset/reconnect không tự restart.
- Đo output bằng multimeter/logic analyzer ở điện áp an toàn; pump vẫn tháo.

Không chạy checklist trên trước khi có firmware, wiring review, test evidence và phê duyệt flash/bench riêng.

## 8. Operator actions

1. Xác nhận model/revision ESP32-CAM/OV2640 và nhận diện COM.
2. Cấu hình secret cục bộ, giữ camera trong LAN riêng.
3. Chạy build-only; giữ log đã che dữ liệu riêng.
4. Chưa upload nếu chưa có approval riêng và xác nhận board/COM.
5. Lấy 30+ mẫu ADC khô và 30+ mẫu ẩm; dùng mạng cô lập nếu không được publish telemetry.
6. Chưa nối relay/pump: actuator chưa tồn tại trong firmware.
7. Sau khi có approval, kiểm tra camera endpoints và sensor API/SQL/Dashboard trong môi trường phù hợp, disposable.

**Hiện trạng:** ESP32-CAM và programmer available theo operator; camera physical NOT VERIFIED; soil calibration NOT VERIFIED; actuator control NO-GO; không flash.
