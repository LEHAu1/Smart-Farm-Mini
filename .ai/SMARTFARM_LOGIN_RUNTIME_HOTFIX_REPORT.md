# Báo cáo hotfix runtime trang đăng nhập

**Ngày:** 02/12/2026 (Asia/Saigon)
**Nhánh:** `feature/development-runtime-integration`

## Kết quả

**BLOCKED cho xác nhận login E2E thành công.** Hotfix frontend và regression tests PASS; Browser MCP xác nhận trang đăng nhập render, scene decor không làm trắng trang, nhưng lần đăng nhập mới bằng thông tin browser autofill hiện có nhận HTTP 401. Chưa có thông tin đăng nhập Development hợp lệ để kiểm tra luồng thành công.

## Nguyên nhân và thay đổi

Root cause crash trước sửa: adapter của `SylvaLivingWorldScene` tìm multiline source theo LF trong khi HTML do Vite cung cấp có thể là CRLF/CR. Variant `sequoia-mist` không tìm thấy đoạn cần thay và ném exception trong render.

- Chuẩn hóa CRLF/CR thành LF trước khi cắt/thay thế source cho mọi variant.
- Thêm React Error Boundary chỉ bao quanh scene trang trí 3D; nền dự phòng và form auth vẫn bên ngoài boundary.
- Bắt lỗi asynchronous khi iframe scene load; nếu frame lỗi thì bỏ frame để giữ nền dự phòng.
- Thêm tests cho LF/CRLF/CR, bốn scene variants, lỗi render/WebGL và login validation.
- Không sửa Authentication business logic, Backend, MQTT, firmware hoặc database.

## Kiểm thử

- Frontend: **80/80 PASS**.
- Typecheck: **PASS**.
- Production build: **PASS**; còn cảnh báo bundle scene 3D lớn hơn 500 kB.
- Browser MCP sau restart: `/login` hiện Sign In form và scene frame; không có màn trắng/crash. Submit mới trả 401 và form giữ thông báo lỗi chung; đây không phải bằng chứng login thành công.
- Google OAuth 403 do origin chưa được cấp phép là lỗi riêng; font trong iframe cảnh 3D còn cảnh báo CORS. Không thay đổi OAuth config.
- `THREE.Clock` deprecated là technical debt riêng, không phải nguyên nhân crash.

## Credential handling

Trong lúc chẩn đoán, Browser MCP snapshot tự đưa một giá trị password được browser autofill vào tool output. Giá trị không được chép vào source, report hoặc lặp lại tại đây. Lần submit trả 401 trên Development nên chưa xác định credential đó còn hợp lệ ở môi trường khác hay không. **Hãy xem credential này là đã lộ và rotate nếu còn được dùng.** Không tự thay đổi credential/ACL trong sprint này.

## Independent QA

QA độc lập xác nhận `/login` render sau restart, có form và scene frame, không có scene crash. QA không đọc/submit thông tin đăng nhập. Fresh authentication vẫn **BLOCKED** do lần submit nhận 401 và thiếu tài khoản Development test đã xác thực.

## Còn lại

1. Cung cấp/chuẩn bị một Development test account hợp lệ theo quy trình được phê duyệt; không gửi password qua chat.
2. Thực hiện fresh login qua Browser MCP và xác nhận route/dashboard/session.
3. Rotate credential autofill nếu nó còn dùng được ở bất kỳ môi trường nào.
4. Xử lý Google OAuth origin riêng nếu cần; kiểm tra font CORS và bundle warning như việc riêng.

**Verdict:** `LOGIN_SCENE_RUNTIME_PASS`; `FRESH_LOGIN_BLOCKED`; chưa đánh dấu login E2E hoàn tất.