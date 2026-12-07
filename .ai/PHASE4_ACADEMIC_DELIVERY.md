# Phase 4 — Handoff hoàn thiện báo cáo học thuật

Ngày rà soát: 07/12/2026
Nhánh: `integration/deadline-delivery`
Nguồn chính: [`docs/project-report-draft.md`](../docs/project-report-draft.md), [`docs/demo-submission-checklist.md`](../docs/demo-submission-checklist.md), [`docs/phase3-evidence/`](../docs/phase3-evidence/), [báo cáo Phase 3](SMARTFARM_DEADLINE_DELIVERY_PHASE3_REPORT.md).

## Tình trạng và ranh giới bằng chứng

- Bản báo cáo học thuật hiện là bản nháp Markdown; thông tin trường/khoa, học phần, giảng viên, sinh viên và học kỳ vẫn là placeholder. Không tự điền hoặc suy đoán các thông tin này.
- Bản nháp đã có mô tả kiến trúc, yêu cầu, API, database, MQTT, bảo mật, irrigation safety, kết quả kiểm thử và Mermaid use-case/ERD. Cần đối chiếu định dạng, rubric, số trang, trích dẫn và quy cách nộp của trường trước khi xuất bản cuối.
- Phase 3 bổ sung Browser MCP authenticated acceptance trên runtime và database disposable. Sensor readings/alert được tạo synthetic; camera là test provider; irrigation là dry-run. Đây là bằng chứng phần mềm/UI, không phải phần cứng.
- Checkpoint HIL trước Phase 3 có bằng chứng lịch sử cho DHT11/float telemetry; Phase 3 không chạy lại MQTT ingestion hoặc đọc sensor vật lý. Không gộp hai loại bằng chứng thành một kết quả test duy nhất.
- Camera ESP32-CAM chưa flash/kiểm tra vật lý. Soil ADC chưa có bộ mẫu khô/ẩm thực nghiệm. WaterTemperature chưa tích hợp. Không có bằng chứng bơm/relay thực thi. `ACTUATOR_CONTROL: NO-GO`.

## Ảnh Phase 3 đã có

Các ảnh đã được chụp qua Browser MCP trên fixture cô lập và không được mô tả là ảnh hardware:

| Ảnh | Nhãn bắt buộc |
|---|---|
| [`dashboard-synthetic-fixture.jpg`](../docs/phase3-evidence/dashboard-synthetic-fixture.jpg) | Dashboard với dữ liệu cảm biến synthetic; thiết bị offline/stale. |
| [`sensors-synthetic-fixture.jpg`](../docs/phase3-evidence/sensors-synthetic-fixture.jpg) | History/aggregate synthetic; SoilMoisture chưa hiệu chuẩn. |
| [`camera-synthetic-test-provider.jpg`](../docs/phase3-evidence/camera-synthetic-test-provider.jpg) | Camera provider TEST ONLY; snapshot/preview tổng hợp, không phải camera vật lý hay stream liên tục. |
| [`irrigation-dry-run-only.jpg`](../docs/phase3-evidence/irrigation-dry-run-only.jpg) | Quyết định và history dry-run; không tạo command hay chạy bơm. |

Ảnh này có thể minh họa giao diện trong báo cáo với chú thích synthetic/dry-run nhìn thấy rõ. Không thay bằng hoặc sửa nhãn để tạo ấn tượng rằng đã có hardware acceptance. Nếu thu được ảnh thiết bị thật, bổ sung riêng kèm ngày, revision, môi trường và người xác nhận; giữ nguyên bằng chứng synthetic hiện tại.

## Phần học thuật cần hoàn tất

1. Thay placeholder thông tin học thuật theo mẫu chính thức; xác nhận tên đề tài, mục tiêu, phạm vi và cách trích dẫn.
2. Bổ sung/kiểm tra sơ đồ kiến trúc triển khai, MQTT telemetry sequence, camera request sequence, irrigation dry-run flow và manual irrigation state machine. Mermaid use-case/ERD hiện có cần render/soát lại theo quy định nộp.
3. Chỉ vẽ hardware wiring diagram sau khi có wiring/pinout thực tế được kiểm tra. Không suy ra relay wiring từ software source.
4. Tạo bảng traceability requirement → implementation → test/evidence → limitation, ghi rõ revision và disposable/live scope.
5. Đồng bộ số liệu test với báo cáo Phase 3: Backend/SQL fixture 346/346; Frontend 146/146; typecheck/build PASS; camera final tests 2/2 independent rerun. Không đổi thành nghiệm thu hardware.
6. Giữ riêng các cảnh báo còn lại: Google OAuth origin 403 và font CORS; các giới hạn camera thật, soil calibration, host safety executable và live DB activation.
7. Hoàn thiện slide, script demo 7 phút và backup demo. Khi demo mất broker/thiết bị, dùng ảnh/log đã gắn nhãn fixture/synthetic; không đọc fixture như dữ liệu trực tiếp.
8. Kiểm tra render theo mẫu trường (DOCX/PDF), liên kết ảnh, captions, mục lục, số trang, độ tương phản và cắt trang; xóa placeholder chỉ khi được chủ dự án cung cấp nội dung thật.

## Release/academic gates

| Gate | Trạng thái |
|---|---|
| Draft Markdown và Mermaid source | Có sẵn; chưa xác minh layout theo template trường |
| Browser software acceptance Phase 3 | PASS, chỉ trên synthetic fixture |
| Phase 3 screenshots | Có 4 ảnh; nhãn synthetic/dry-run phải được giữ |
| Phase 3 tests | Backend/SQL 346/346; Frontend 146/146; typecheck/build PASS |
| Camera vật lý | NOT VERIFIED |
| Soil calibration vật lý | NOT VERIFIED; thiếu 30+30 mẫu ADC |
| Live database deployment | Chưa được kiểm tra trong Phase 3; cần approval riêng cho preflight/backup/clone |
| Relay/pump | NO-GO; không có GPIO adapter/command integration/physical acceptance |
| Academic final format | NOT READY; placeholder và format trường còn chờ |

## Bản nộp dự phòng

Nếu camera/soil/hardware không qua acceptance trước feature freeze, giữ demo monitoring đã xác minh, trình bày camera như software/test provider, ghi SoilMoisture là raw ADC chưa hiệu chuẩn, giữ irrigation dry-run và điều khiển vật lý tắt. Không trì hoãn việc hoàn thiện báo cáo/slide phụ thuộc phần cứng; dùng bảng giới hạn để trình bày trung thực.
