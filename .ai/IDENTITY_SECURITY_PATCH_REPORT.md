# Báo cáo đóng gói bảo mật Identity/.NET 10

Ngày: 11/12/2026
Nhánh kiểm tra: `codex/identity-security-1016`
HEAD trước bảo trì: `c31489bab2fee8c0088d88f594693fd81eaba31a`
Mốc tích hợp được bảo toàn: `integration/deadline-delivery` (`335b4087f4797d1481f59dc3d0d1ef57761a6a2c` là ancestor/merge-base).

## Thay đổi trong phạm vi được duyệt

- `Microsoft.AspNetCore.Identity.EntityFrameworkCore`: `10.0.0` → `10.0.16`.
- `Microsoft.EntityFrameworkCore.SqlServer`: `10.0.13` → `10.0.16`.
- `Microsoft.EntityFrameworkCore.Design`: `10.0.13` → `10.0.16`.
- `RuntimeFrameworkVersion` được pin `10.0.16`.
- Thêm `global.json` pin SDK `10.0.405`, `rollForward=latestPatch`.
- Không nâng package khác, không suppress advisory, không sửa migration/schema.

Microsoft phát hành .NET `10.0.16` và SDK `10.0.405` ngày 08/12/2026; SDK này mang Runtime và ASP.NET Core Runtime `10.0.16`. Advisory GHSA-47j5-f64q-w7xc ảnh hưởng `Microsoft.AspNetCore.Identity.EntityFrameworkCore` và `Microsoft.Extensions.Identity.Core` tới `10.0.15`; bản vá là `10.0.16`.

- [Microsoft .NET 10.0.16 release notes](https://github.com/dotnet/core/blob/main/release-notes/10.0/10.0.16/10.0.16.md)
- [Microsoft .NET 10 download/release page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
- [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc)

## Kết quả xác minh

| Kiểm tra | Kết quả | Bằng chứng |
|---|---|---|
| SDK/runtime chính thức | PASS | Cài SDK `10.0.405` vào `%LOCALAPPDATA%\SmartFarmDotNet\10.0.405`, không đổi PATH/system SDK; runtime list gồm `Microsoft.NETCore.App` và `Microsoft.AspNetCore.App` `10.0.16`. |
| Restore | PASS | `dotnet restore backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj`, mọi project restore thành công. |
| Vulnerability audit | PASS | `dotnet list package --vulnerable --include-transitive` cho WebAPI và UnitTests: không package vulnerable. |
| Package graph | PASS | EF Design, EF Core, Relational, SQL Server đều resolve `10.0.16`; Identity EF resolve `10.0.16`. |
| Release build | PASS | WebAPI Release build: 0 warning, 0 error. |
| Auth/token regressions | PASS | `SecurityRemediationTests`, `AuthProfileServiceTests`, `TokenServiceTests`, `RefreshTokenTests`: 21/21; TRX tại `%TEMP%\SmartFarm-Identity1016-Auth-Results\identity-auth-regression.trx`. |
| Model/schema compatibility | PASS | EF CLI `10.0.16`: “No changes have been made to the model since the last migration.” Không chạy migration. Hai cảnh báo sentinel mặc định `Camera.ConnectionStatus` và `DeviceCommand.Status` là cảnh báo model validation đã có, không tạo model drift và không được sửa trong scope. |
| Runtime loaded | PASS | Backend Testing process dùng dotnet SDK-local; process modules xác nhận CoreCLR, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.Extensions.Identity.Core`, `Microsoft.EntityFrameworkCore.SqlServer` đều từ `10.0.16`. |
| Runtime guards | PASS | `/health/ready` 200, DB Ready và đúng fixture; MQTT Disabled, telemetryReady=false, command creation=false, dispatch=false, ACK subscription=false, AlertEngine=false, aggregation=false. |
| Data integrity | PASS | Chỉ fixture `SmartFarmActuatorAcceptance_20261211_5F7C2A11`: trước/sau runtime `Users=1`, `Devices=1`, `Commands=0`, `Rules=0`, `RuleAudit=0`; `DBCC CHECKCONSTRAINTS` không báo lỗi. Không có DB write. |
| Cleanup | PASS | Backend thử nghiệm dừng graceful; cổng 5284 được giải phóng. |

## An toàn và phạm vi

Không truy cập SmartFarmMiniDb hay database cũ; không chạy migration; không phát MQTT; không chạm phần cứng; không thay đổi ACL; không sửa credentials; không có remote operation. Runtime health chỉ đọc fixture cô lập. Không có migration/schema diff.

## Delivery readiness

**SECURITY_MAINTENANCE: PASS.** Các gate được duyệt đã đạt; chờ commit cục bộ sau lần rà staged diff cuối. Chưa push, PR, merge hoặc promote. Nhánh giữ nguyên ancestry của `integration/deadline-delivery`; không thay đổi nhánh/reference Phase 7.
