# Yêu cầu phê duyệt tùy chọn — Migration SmartFarmMiniDb #8–#12

**Trạng thái: CHƯA ĐƯỢC PHÉP THỰC THI.** Nội dung này chỉ chuẩn bị phạm vi xin phê duyệt riêng; Phase 7 không kết nối hoặc thay đổi `SmartFarmMiniDb`.

## Danh tính và cơ sở hiện có

- Database mục tiêu dự kiến: `SmartFarmMiniDb`.
- SQL Server dự kiến theo bằng chứng lịch sử: `(localdb)\MSSQLLocalDB`, máy `LAPTOP-UKV16E8V`.
- MDF/LDF theo lần kiểm tra lịch sử: `C:\Users\Lenovo\SmartFarmMiniDb.mdf` và `C:\Users\Lenovo\SmartFarmMiniDb_log.ldf`.
- Lần đọc lịch sử ghi nhận 8 migration rows. Đây **không phải** trạng thái hiện tại; cần preflight mới tại maintenance window.
- Database demo độc lập được giữ nguyên: `SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38`.
- Source revision làm chuẩn: `f2afda4a6621c06f1492e6bcbcd6954a62121000`. Branch hiện tại có thêm commit tài liệu Phase 6 `238ee84191f05db2a01c7a82bf4688bdbb63e99`; migration source không thay đổi giữa hai revision.

## Migration target

Migration lineage hiện có gồm 12 migration. Lệnh EF dưới đây nhắm migration #12; EF sẽ chỉ áp dụng các migration chưa có trong `__EFMigrationsHistory`, nếu preflight xác nhận lineage hợp lệ. Tên migration #8–#12:

1. `20261204120000_AddTelemetryAlertResolutionAndActiveIndex`
2. `20261205100738_AddCameraMonitoring`
3. `20261207120000_AddManualIrrigationSafety`
4. `20261207142449_AddAutomaticIrrigationEvaluationHistory`
5. `20261208082437_AddCameraSnapshotCaptureSource`

SHA-256 ở candidate đã kiểm tra:

| File | SHA-256 |
|---|---|
| `20261204120000_AddTelemetryAlertResolutionAndActiveIndex.cs` | `C9CC0A8EFB64E014EC7E062D3DC8F1C0570EF84A8848F616E506C838F4B7FB3E` |
| `20261204120000_AddTelemetryAlertResolutionAndActiveIndex.Designer.cs` | `1B44D11561D2882E903AF45F1A91EB113C5ACA2A9C0B65B5D02160F3E7C00FA6` |
| `20261205100738_AddCameraMonitoring.cs` | `90602E345EE36E48FFE5A6CD6CE8F9D5644B905804729AD8E92528D948FA3E67` |
| `20261205100738_AddCameraMonitoring.Designer.cs` | `9ACAADEFB3C13286C9532438E06F3E78F49082E3CDA65B80B9CE612BF4B9C168` |
| `20261207120000_AddManualIrrigationSafety.cs` | `187C75574B4245D1A5A57E13B93632493009E0729DFADFADBB7AF86E77EABAC5` |
| `20261207142449_AddAutomaticIrrigationEvaluationHistory.cs` | `B768BC94A742705AA0CF71B922F0766771102885BA438A8B5FCF94E5985A3CE9` |
| `20261207142449_AddAutomaticIrrigationEvaluationHistory.Designer.cs` | `29C837D2FBD7F35C0C0B9061684322999C2EF4EEA14F15EC6AD3B143FAA2CCA8` |
| `20261208082437_AddCameraSnapshotCaptureSource.cs` | `242692E923375B970C2D85C36ECB1FE920ED454F9C0E5D1860E6E142EC88D787` |
| `20261208082437_AddCameraSnapshotCaptureSource.Designer.cs` | `FC24F63CEF031A4D307E0DAC14DCBB50F072B0974237B4C7252B3B0403D84A93` |
| `SmartFarmDbContextModelSnapshot.cs` | `AC2A80F3C37D79AB81BE74A444FC06F9594483962359372BC4F9A145270E87B8` |

Any hash change invalidates this review and requires a new rehearsal/QA decision.

## Điều kiện cần đạt trong maintenance window

1. Người vận hành xác nhận thời gian bảo trì và cho phép riêng việc ghi vào `SmartFarmMiniDb`.
2. Dừng Backend writer một cách graceful; xác minh không còn tiến trình ứng dụng ghi vào database.
3. Đọc lại SQL Server, `DB_NAME()`, MDF/LDF, history, schema preconditions, dữ liệu nghiệp vụ, command statuses và dung lượng ổ đĩa. Không dùng counts/PID cũ làm guard.
4. So sánh migration hashes với bảng trên và kiểm tra đúng lineage; dừng nếu database đã ở trạng thái khác hoặc có schema drift chưa giải thích.
5. Tạo backup mới `COPY_ONLY, CHECKSUM` tại đường dẫn duy nhất, không tồn tại trước đó; chạy `RESTORE VERIFYONLY` và `RESTORE FILELISTONLY`. Không dùng `WITH REPLACE`.
6. Giữ bản sao lưu và rollback restore path sẵn sàng trước khi migration.
7. Giữ command creation, dispatch, ACK subscription và actuator control disabled. Không gửi MQTT command.

## Backup / verify commands dự kiến — không chạy trong Phase 7

Trước khi đặt giờ bảo trì, xác nhận thư mục backup trên D: tồn tại, SQL Server service identity có quyền ghi, đủ dung lượng, và tạo một tên file mới có GUID; dừng nếu file đã tồn tại. Ví dụ dưới đây chỉ là mẫu, không phải đường dẫn đã được xác minh:

```sql
BACKUP DATABASE [SmartFarmMiniDb]
TO DISK = N'D:\SmartFarmBackups\SmartFarmMiniDb_Phase7_<unique-guid>.bak'
WITH COPY_ONLY, CHECKSUM, STATS = 5;
```

Sau khi backup hoàn tất, trên Windows host chạy read-only verification với đúng cùng file path:

```powershell
sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d master -b -Q "RESTORE VERIFYONLY FROM DISK=N'D:\SmartFarmBackups\SmartFarmMiniDb_Phase7_<unique-guid>.bak' WITH CHECKSUM;"
sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d master -b -Q "RESTORE FILELISTONLY FROM DISK=N'D:\SmartFarmBackups\SmartFarmMiniDb_Phase7_<unique-guid>.bak';"
```

`<unique-guid>` phải được thay bằng UUID mới; không dùng file đã có, `WITH REPLACE`, hoặc xóa artifact cũ. Thư mục, quyền và dung lượng phải được kiểm tra lại trong maintenance window.

## Lệnh dự kiến — không chạy trong Phase 7

PowerShell tại repository root, sau khi phê duyệt cuối và tất cả preflight đạt:

```powershell
dotnet ef database update 20261208082437_AddCameraSnapshotCaptureSource `
  --project backend/SmartFarm.Infrastructure/SmartFarm.Infrastructure.csproj `
  --startup-project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj `
  --context SmartFarmDbContext `
  --configuration Release `
  --connection "Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=SmartFarmMiniDb;Integrated Security=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
```

`dotnet ef database update` là thao tác ghi. Không thực hiện từ launcher demo. Trước lệnh phải chạy lại toàn bộ preflight và xác minh kết nối đang trỏ đúng database; connection string ở đây chỉ là bản dự kiến từ cấu hình LocalDB lịch sử.

## Hậu kiểm và rollback

- Kỳ vọng history có đúng lineage đến #12; kiểm tra schema, defaults/nullability/indexes/constraints, `CaptureSource`, dữ liệu nghiệp vụ, command status/payload, model drift và EF no-op.
- Nếu bất kỳ hậu kiểm nào fail: giữ Backend dừng; không chạy `Down` mù quáng và không overwrite database. So sánh với baseline backup; nếu rollback bằng SQL không an toàn, chỉ restore backup theo một kế hoạch được phê duyệt riêng, sau khi xác minh target database/file identity và không có writer. Không xóa MDF/LDF/backup.
- Chỉ khởi động lại Backend sau khi hậu kiểm được QA xác nhận; giữ telemetry-only và các cờ command disabled.

## Phê duyệt cần thiết

Người vận hành cần phê duyệt riêng: (a) maintenance window, (b) tạo backup mới, (c) chạy migration #8–#12 trên đúng `SmartFarmMiniDb`, và (d) quy trình recovery/restore nếu hậu kiểm fail. Tài liệu này không cấp các quyền đó.
