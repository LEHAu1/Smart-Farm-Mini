# Phase 9 — báo cáo hardening bảo mật công khai (phạm vi đã triển khai)

**Branch baseline:** `codex/phase8-release-candidate`, Phase 8 HEAD `3e8461e92499957c20be0f0a28ee3edafcda3486`.

## Thay đổi

- `ProductionApiSecurityMiddleware` được gắn sau `UseGlobalExceptionHandler()` và trước Swagger/CORS/auth pipeline. Middleware đặt giới hạn request body tối đa 6 MiB qua `IHttpMaxRequestBodySizeFeature` trước khi gọi middleware tiếp theo. Đây là giới hạn API chung; upload snapshot vẫn có giới hạn ứng dụng nhỏ hơn 5 MiB.
- Middleware thêm `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy` tắt camera/microphone/geolocation, và `Cross-Origin-Resource-Policy: same-origin`. Với môi trường không phải Development, đặt CSP chặn mặc định (`default-src 'none'`, không frame/base/form). CSP không được thêm trong Development để không phá Swagger UI.
- Policy `auth-endpoints` giới hạn register/login/Google login/refresh token ở 20 yêu cầu mỗi phút cho từng địa chỉ peer được ASP.NET Core nhìn thấy; hàng đợi bằng 0. Các route vẫn đi qua account lockout hiện hữu.
- Forwarded headers chỉ chấp nhận một hop từ proxy loopback IPv4/IPv6. Backend chỉ xử lý `X-Forwarded-For` và `X-Forwarded-Proto`; known networks bị xóa. Middleware chạy trước HTTPS redirection, request logging và rate limiter. Proxy phải loại bỏ forwarded headers do client gửi và ghi đè chúng từ IP ingress đã xác minh.
- Đăng ký tài khoản có server-side switch `Authentication:RegistrationEnabled`: base config false, Development true. Nếu tắt, POST `/api/Auth/register` trả 404 trước khi gọi service tạo account. Khi thiếu config, chỉ Development mở theo hành vi local hiện tại; môi trường khác fail-closed. `/health/ready` hiển thị `registrationEnabled` để launcher nội bộ kiểm tra.
- Frontend có build flags `VITE_PLANT_DOCTOR_ENABLED` và `VITE_PUBLIC_REGISTRATION_ENABLED`. Cả hai mặc định false trong production build; đăng ký mặc định vẫn khả dụng với Vite Development. Plant Doctor navigation/route và Register link/route bị bỏ khỏi UI nếu flag tương ứng tắt. Đây không thay thế server-side gate.
- Readiness JSON trả các boolean `plantDoctorImageAssessmentEnabled` và `plantDoctorChatEnabled` từ server options để launcher kiểm tra Release B trước khi bật proxy. Proxy phải tiếp tục chặn mọi đường `/health` từ bên ngoài.

## Kiểm thử thực tế

- Backend focused: `dotnet test backend/SmartFarm.UnitTests/SmartFarm.UnitTests.csproj --no-restore --filter 'FullyQualifiedName~TrustedForwardedHeadersPolicyTests|FullyQualifiedName~ProductionApiSecurityMiddlewareTests|FullyQualifiedName~AuthEndpointRateLimitPolicyTests|FullyQualifiedName~Register_WhenPublicRegistrationDisabled|FullyQualifiedName~Ready_ExposesCommandCreationDisabled'` — **9/9 PASS**. TRX: `backend/SmartFarm.UnitTests/TestResults/Phase9SecurityProxyFinal.trx`. Kiểm thử xác nhận trust chỉ từ loopback proxy một hop, header spoof từ remote và malformed XFF bị bỏ qua, partition theo IP hiệu lực, request/body headers, disabled registration trước service call, readiness flags.
- Frontend: `npm run test -- src/config/feature-flags.test.ts src/components/layout/Navigation.test.tsx src/pages/Login/Login.test.tsx` — **17/17 PASS**. jsdom có cảnh báo Canvas “not implemented” từ scene trang đăng nhập; không làm fail test.
- `npm run typecheck` — **PASS** sau route, login link và navigation gate changes.

## Giới hạn và trạng thái

- Rate limiter là in-process; bucket reset khi restart. Backend chỉ trust loopback proxy theo policy hẹp, nhưng chưa xác minh tunnel thật chứng minh proxy loại bỏ header đầu vào và ghi đè XFF từ IP Cloudflare hợp lệ. Nếu proxy không làm đúng, nhiều client có thể cùng bucket loopback; abuse protection theo client chưa được xác nhận public. Caller không phải loopback không thể giả địa chỉ bằng XFF.
- Request-body limit chỉ thực thi trên server có `IHttpMaxRequestBodySizeFeature` và trước khi endpoint đọc body; giới hạn ứng dụng hiện có tiếp tục kiểm soát upload snapshot. Kiểm thử xác minh feature được gán, chưa chạy kiểm thử HTTP end-to-end với payload vượt giới hạn trên Kestrel.
- Các header được kiểm thử bằng middleware unit test, chưa xác minh qua HTTPS/Cloudflare. Đây là header trên phản hồi API, không phải xác nhận CSP của HTML frontend. HSTS, CSP frontend, giới hạn tổng connection/concurrency, thời hạn kết nối, quota AI toàn cục, giới hạn lịch sử/snapshot, auth abuse qua nhiều tiến trình và CSRF chưa được xác minh đầy đủ.
- Release B phải đặt `PlantDoctor:Release:EnableImageAssessment=false`, `PlantDoctor:Release:EnableChat=false`, `Authentication:RegistrationEnabled=false`; `/health/ready` báo trạng thái hiệu lực. Proxy phải chặn health routes từ bên ngoài. Frontend flags không thay thế server-side checks.
- Không chạy dịch vụ công khai, không thay DNS/tunnel, không sửa DB, không kết nối MQTT, không dùng phần cứng và không thay đổi actuator locks.

## Verdict

**Local security changes: PASS trong phạm vi kiểm thử tập trung. Public abuse/security readiness: BLOCKED / NO-GO.** Policy tin cậy reverse proxy đã được kiểm thử cô lập; public ingress chưa được kiểm chứng qua tunnel. Chưa có bằng chứng external HTTPS, CSP frontend, connection caps, distributed/global budget hay Browser E2E trên public-like runtime.
