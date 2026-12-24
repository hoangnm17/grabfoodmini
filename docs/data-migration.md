# Chuyển dữ liệu an toàn

Không script nào xóa database hoặc volume. Backup trước cutover; dừng ghi vào nguồn trong export/import để có snapshot ổn định. Giữ export để kiểm toán và rollback, không đưa vào Git. Rollback ứng dụng cần trỏ lại nguồn và ngừng service mới; không thể tự hợp nhất các ghi mới ở hai phía.

## Auth Mongo -> Mongo replica set

Image Mongo `latest` đã có trên máy khảo sát là **8.2.6**. Không mount volume 8.2 vào binary 8.0. Compose mới dùng volume tên `mongo-auth-rs-data`, giữ volume `mongo-data` cũ nguyên vẹn. Di chuyển account qua JSONL cho các fields đã biết thay vì downgrade data files. MONGO_URI nguồn là standalone được; URI đích phải là replica set.

```powershell
$env:MONGO_URI='<source Mongo auth database URI>'
node scripts/migrate-auth.cjs export artifacts/identities.jsonl
$env:MONGO_URI='<target Auth replica set URI>'
node scripts/migrate-auth.cjs import artifacts/identities.jsonl
node scripts/migrate-auth.cjs import artifacts/identities.jsonl
node scripts/migrate-auth.cjs verify artifacts/identities.jsonl
```

Giữ ObjectId, bcrypt hash, phone, role, username, email; không nhập refresh token cũ. Validate ID/hash/phone và source uniqueness trước khi ghi. Existing ID hoặc phone khác dữ liệu gây lỗi, không overwrite. Import từng account trong transaction có thể tiếp tục sau crash; chạy lại bỏ qua bản ghi khớp. Không log hash. Export chứa hash, phải bảo vệ bằng quyền filesystem và lưu trữ phù hợp.

## User profiles Mongo -> SQL Server

Khảo sát thấy collection Mongoose `userprofiles`: `_id`, `userId` string, `fullName`, `address`, `avatar`. SQL giữ `UserId` làm key logic, `LegacyId` unique để mapping `_id` cũ. Không parse ObjectId thành Guid. Import profile **trước** identity backfill để tránh tranh chấp projection rỗng; dừng User consumer trong cutover.

```powershell
$env:SOURCE_MONGO_URI='<legacy user database URI>'
node scripts/export-profiles.cjs artifacts/profiles.jsonl
$env:DB_CONNECTION_STRING='<User database SQL connection>'
dotnet ef database update --project services/user-service
dotnet run --project tools/ProfileImport -- artifacts/profiles.jsonl
dotnet run --project tools/ProfileImport -- artifacts/profiles.jsonl
dotnet run --project tools/ProfileImport -- artifacts/profiles.jsonl --verify
```

Importer kiểm tra toàn bộ field lengths và unique mapping trước ghi, dùng local serializable transaction, không tạo FK sang Auth. Chạy lại so sánh **từng field**, IDs và mapping; khác dữ liệu báo conflict, không ghi đè profile đã được người dùng cập nhật. `--verify` chỉ đọc, báo count và SHA-256 file nguồn. Nếu profile đã được projection tạo trước, operator cần đối chiếu/merge có kiểm soát; importer không tự chọn bên thắng. Test nguồn giả lập dùng đúng collection/schema đã khảo sát, không thay cho validation dữ liệu thật của người dùng.

Sau khi import account/profile, bật Auth và chạy:

```powershell
$env:MONGO_URI='<target Auth replica set URI>'
node scripts/backfill-identities.cjs
node scripts/backfill-identities.cjs
```

Backfill ghi vào Auth outbox trong Mongo transaction, eventId cố định `identity-backfill:{ObjectId}:v1`; rerun không thay body/sent state. User nhận IdentityRegistered sẽ giữ profile đã import, phát acknowledgement để Auth đồng bộ `profileSyncedAt`. Kiểm tra outbox/inbox và field values trước khi chuyển frontend.

## Restaurant và Order/Payment

Restaurant hiện dùng SQL Server, int IDs được giữ. Hai migrations cũ còn nguyên; sửa snapshot nền sai để phản ánh migration thứ hai trước khi sinh migration mới. Migration choreography thêm reservation/inbox/outbox và rowversion, không reset schema.

Database mới đã chạy tuần tự từ initial migration trong integration. Database hiện hữu đã ở migration thứ hai có thể nhận migration mới sau backup và kiểm tra model. Nếu chỉ ở `InitialCreate` mà có Dishes, migration thứ hai cũ thêm RestaurantId=0 rồi FK: cần operator cung cấp mapping quán thực tế trước khi áp dụng. Không tự gán quán, xóa món hoặc tắt FK để vượt lỗi. Kiểm tra `__EFMigrationsHistory` và sinh SQL script để review trên bản sao dữ liệu trước upgrade này.

Order/Payment HEAD cũ không lưu đơn hoặc payment xuống database, nên không có collection schema đáng tin cậy để viết importer. Nếu môi trường ngoài repository có dữ liệu bổ sung, cần export/schema thực tế để viết mapping tương ứng. Không khẳng định đã chuyển dữ liệu production.
