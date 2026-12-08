# Architecture & System Diagrams

Các sơ đồ SVG trong [`../phase4-diagrams/`](../phase4-diagrams/) mô tả software architecture, data flow, camera proxy, irrigation safety và dry-run evaluator. Chúng không phải sơ đồ wiring phần cứng.

| File | Nội dung |
|---|---|
| `architecture.svg` | ESP32 → MQTT → Backend → SQL → Web client |
| `erd.svg` | Quan hệ dữ liệu khái quát; cần đối chiếu migration/ModelSnapshot khi nộp |
| `mqtt-telemetry-sequence.svg` | Luồng telemetry và lưu reading |
| `camera-sequence.svg` | Hai đường tách biệt: authenticated backend proxy tới camera/provider và Browser Screen Capture demo do người dùng chọn. Đường Screen Capture chỉ upload JPEG, không phải ESP32-CAM footage/status; physical camera vẫn DEFERRED/NOT VERIFIED. |
| `irrigation-safety-state.svg` | State machine phần mềm; không chứng minh relay/bơm vật lý |
| `automatic-irrigation-dry-run.svg` | Đánh giá rule ở dry-run, không tạo command |

Nguồn editable chính cho nội dung/sơ đồ là Mermaid trong `docs/project-report-draft.md`. SVG là ảnh vector để chèn vào Word/PDF. Chưa có wiring diagram vì board, relay polarity và pinout chưa được xác minh.

