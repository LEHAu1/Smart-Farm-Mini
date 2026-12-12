# Architecture & System Diagrams

Các sơ đồ SVG trong [`../phase4-diagrams/`](../phase4-diagrams/) mô tả software architecture, data flow, camera proxy, Screen Capture demo path, irrigation safety và dry-run evaluator. Chúng không phải sơ đồ wiring phần cứng.

| File | Nội dung |
|---|---|
| `architecture.svg` | ESP32 → MQTT → Backend → SQL → Web client; một lane riêng mô tả local plant page → browser capture → JPEG upload. Source hiện có 12 migrations; không phải bằng chứng mọi migration đã được áp dụng. |
| `erd.svg` | Quan hệ dữ liệu khái quát, gồm `CameraSnapshot.CaptureSource`; source có 12 migrations, #12 thêm field này. Cần đối chiếu migration/ModelSnapshot khi nộp. |
| `mqtt-telemetry-sequence.svg` | Luồng telemetry và lưu reading |
| `camera-sequence.svg` | Hai đường tách biệt: authenticated backend proxy tới camera/provider và local HTML plant scene → user-selected browser Screen Capture → một JPEG upload. Plant scene không gọi mạng; screenshot không phải ESP32-CAM footage/status. Physical camera vẫn DEFERRED/NOT VERIFIED. |
| `irrigation-safety-state.svg` | State machine phần mềm; không chứng minh relay/bơm vật lý |
| `automatic-irrigation-dry-run.svg` | Đánh giá rule ở dry-run, không tạo command |

Nguồn editable chính cho nội dung/sơ đồ là Mermaid trong `docs/project-report-draft.md`. SVG là ảnh vector để chèn vào Word/PDF. Chưa có wiring diagram vì board, relay polarity và pinout chưa được xác minh.

