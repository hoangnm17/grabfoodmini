# Khảo sát và kế hoạch chuyển đổi

Khảo sát working tree ngày 2026-10-28, trước khi sửa. Repository thực tế nằm trong `grabfood-microservices/`; thư mục cha chỉ chứa solution Visual Studio. Không có frontend trong repository này. Working tree đã có nhiều thay đổi của người dùng, gồm việc xóa Order/Payment cũ; không reset hoặc xóa dữ liệu/volume.

| Service | Hiện trạng đã đọc | Đích và cách chuyển |
|---|---|---|
| Auth | Express JS, Mongoose, bcrypt; `/auth/register`, `/login`, `/logout`, `/refresh`, `/guest`; JWT HMAC, claims `userId` hoặc `id`; chưa có outbox | NestJS 11 + TypeScript, Mongo replica set; giữ routes và collection `users`, giữ ObjectId dưới dạng string; RS256, `sub`, `role`, `permissions`; refresh opaque có hash, rotation nguyên tử |
| User | Express/Mongo, GET/PUT `/api/v1/users/me`; profile `userId`, `fullName`, `address`, `avatar`; tự tạo profile khi PUT | ASP.NET Core 10/EF Core/SQL Server, database riêng; tạo qua IdentityRegistered, GET/PUT trả 202 PROFILE_PENDING khi chưa đồng bộ; migration có mapping ID |
| Restaurant | .NET 10/EF 10.0.8/SQL, CRUD `/api/Restaurants`, `/Menus`, `/Categories`, `/Dishes`; stock có sẵn; MassTransit ReserveStockCommand, commit rồi publish; migration snapshot cũ | Giữ CRUD/ID int trong SQL, ID string trên event; raw AMQP JSON chung; reservation theo orderId, conditional stock update; outbox/inbox và compensation; bảo vệ ghi bằng admin JWT |
| Order | File bị xóa trong working tree. Bản HEAD Express không lưu đơn, gọi REST lấy menu-item rồi gọi Payment; trả PAID/CANCELLED ngay | ASP.NET Core + SQL riêng, POST 202, GET có ownership, idempotency key, choreography và deadline lưu bền |
| Payment | Bản HEAD mock Express: amount > 15 thì lỗi; chưa có provider/DB, Compose chưa chạy service | ASP.NET Core + SQL riêng, durable mock provider, stable payment/refund keys, UNKNOWN và reconciliation, compensation có xác nhận |
| Hạ tầng | Mongo standalone `latest`, SQL password hardcode, Rabbit 3; mongo không có healthcheck dù depends_on cần; thiếu Payment | Compose replica set, SQL databases riêng, Rabbit topic/quorum queues, secrets qua env và file PEM; không gateway vì chưa cần |

## Thứ tự thực hiện

1. Khảo sát routes/schema/use cases/call graph; lưu bảng này.
2. Định nghĩa JSON Schema và trạng thái/compensation trong `contracts/`, `docs/saga.md`.
3. Technical messaging: topology, confirms+mandatory, SQL/Mongo outbox lease, transactional inbox, retry bền vững và DLQ.
4. Auth/User và contract/JWT interoperability.
5. Giữ Restaurant CRUD, thêm reservation; triển khai Order/Payment và recovery workers.
6. Migration, integration/fault tests, Compose, runbook và kết quả kiểm tra thực tế.

## Tương thích và dữ liệu

- Không có dữ liệu đơn bền vững trong implementation HEAD. Không bịa migration đơn cũ. Script chỉ hỗ trợ collection profile đã biết; dữ liệu Restaurant hiện là SQL int và được giữ nguyên.
- Không có frontend để sửa tại đây. Frontend phải chuyển sang `sub` (không tự giải mã để phân quyền), xử lý POST order 202 + poll, gửi Idempotency-Key, restaurantId, fulfillment, paymentMethod; tiếp tục dùng menuItemId như alias dishId. Giá client bị bỏ qua. Guest QR phải dùng token gắn restaurant/table.
- HMAC token cũ bị hết hiệu lực ở cutover; người dùng đăng nhập lại, không duy trì bộ xác thực yếu song song. Bcrypt hash/phone/ObjectId cũ được giữ nguyên. Refresh token cũ không được chuyển; đăng nhập lại.
- Restaurant migrations cũ được giữ; migration mới phải dựa trên model hiện tại và kiểm tra cả database mới/lịch sử migration có sẵn. Không tự sửa dữ liệu lỗi để vượt qua migration.
- Local chỉ dùng một SQL instance, không FK/query/transaction xuyên database. Auth/User chỉ liên kết bằng identity string. UserProfileCreated chỉ xác nhận đồng bộ, không tham gia Saga đặt món.

## Phiên bản

Chọn .NET/ASP.NET Core/EF Core 10 LTS; SDK local 10.0.203, EF/JWT bearer 10.0.14 (nâng patch từ code hiện tại). NestJS 11.2.8 chạy trên Node 22.11 local; image Node 24 LTS. RabbitMQ.Client 7.2.0, amqplib 0.10.9; SQL Server 2022, MongoDB 8 replica set, RabbitMQ 4.3 management. Lockfile và csproj là nguồn chính xác cho patch đã restore. Deployment cần cập nhật patch bảo mật trước production.

Nguồn xác minh compatibility: [Microsoft support](https://dotnet.microsoft.com/en-us/platform/support/policy), [EF providers](https://learn.microsoft.com/en-us/ef/core/providers/), [Nest migration](https://docs.nestjs.com/migration-guide), [Node LTS](https://nodejs.org/en/blog/migrations/v22-to-v24), [Rabbit .NET confirms](https://www.rabbitmq.com/tutorials/tutorial-seven-dotnet).
