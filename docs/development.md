# Phát triển và kiểm thử

Chạy các lệnh dưới đây từ thư mục chứa [GrabFood.slnx](../GrabFood.slnx). Xem [README](../README.md) để chạy toàn bộ hệ thống bằng Docker Compose.

## Môi trường

| Thành phần | Cấu hình |
| --- | --- |
| Auth | NestJS 11, TypeScript 5.9, Node 24 trong Docker |
| User, Restaurant, Order, Payment | .NET 10 và EF Core 10 |
| Dữ liệu | SQL Server 2022 Developer cổng 14333, MongoDB 8 replica set `rs0` cổng 27018 |
| Messaging | RabbitMQ 4.3 cổng 5672, [trang quản trị](http://localhost:15672) cổng 15672 |

Xem [package-lock.json](../package-lock.json), [Directory.Build.props](../Directory.Build.props), các file `.csproj` và [Docker Compose](../docker-compose.yml) để kiểm tra phiên bản cụ thể.

## Chạy service trên máy

Nếu muốn debug trực tiếp, chỉ khởi động database và RabbitMQ trong Docker. Dừng các service đang dùng cùng cổng trước khi chạy.

```powershell
npm ci
npm run build
dotnet build GrabFood.slnx -m:1
node scripts/init-local.cjs
docker compose --env-file .env.local up -d mssql mongo rabbitmq
node scripts/local-runtime.cjs
```

Chờ các container báo healthy trước khi chạy script cuối. Nhấn Ctrl+C để dừng các tiến trình do script khởi động. Log nằm trong `artifacts/`.

Khi chạy một service .NET riêng lẻ, cấu hình `DB_CONNECTION_STRING`, `JWT_PUBLIC_KEY_FILE`, `RabbitMQ__Uri`, `AUTO_MIGRATE` và `ASPNETCORE_URLS`. Ví dụ sau dùng cấu hình từ môi trường hiện tại.

```powershell
dotnet run --project services/order-service --no-launch-profile
```

Auth dùng `MONGO_URI`, `RABBITMQ_URI`, `JWT_PRIVATE_KEY_FILE` và `JWT_PUBLIC_KEY_FILE`. Các service cần thống nhất `JWT_ISSUER`, `JWT_AUDIENCE` và `CORS_ORIGINS`. Giữ file `.env.local`, khóa trong `.secrets/` và dữ liệu export ngoài Git.

## Docker

Dùng thư mục gốc của repository làm build context. Bốn service .NET dùng chung [Dockerfile.dotnet](../Dockerfile.dotnet). Thay `order-service` bằng tên thư mục của service muốn build. Auth có Dockerfile riêng.

```powershell
docker build -f Dockerfile.dotnet --build-arg SERVICE=order-service -t grabfood-order .
docker build -f services/auth-service/Dockerfile -t grabfood-auth .
```

## Migration và hợp đồng sự kiện

Compose local bật tự động chạy migration. Khi chạy thủ công, đặt `DB_CONNECTION_STRING` đúng database của **từng service** trước mỗi lần cập nhật. Ví dụ cho User sau khi đặt biến môi trường tương ứng.

```powershell
dotnet tool restore
dotnet ef database update --project services/user-service
```

Đọc [hướng dẫn chuyển dữ liệu](data-migration.md) trước khi nâng cấp database cũ. Môi trường local dùng tài khoản SQL quản trị để tạo database. Khi triển khai thực tế, dùng tài khoản giới hạn riêng cho từng service và tách bước chạy migration.

Sửa định nghĩa sự kiện trong [generate-contracts.cjs](../scripts/generate-contracts.cjs), sau đó chạy `npm run contracts` để tạo schema, cấu hình RabbitMQ, kiểu TypeScript, bản ghi C# và tài liệu sự kiện. Build lại cả Auth và .NET trước khi chạy test.

## Kiểm thử tích hợp

Chạy [các bước build và test nhanh](../README.md#build-và-kiểm-thử) trước. Bộ integration dùng SQL Server, RabbitMQ và MongoDB thật. Chỉ chạy trên môi trường thử nghiệm riêng vì script sẽ tạo dữ liệu, dừng tiến trình test và khởi động lại broker.

```powershell
docker compose --env-file .env.local -p grabfood-saga-test -f docker-compose.yml -f docker-compose.test.yml up -d mssql mongo rabbitmq
node tests/integration.cjs
```

Chờ ba container sẵn sàng trước lệnh cuối. [Bộ test](../tests/integration.cjs) tự khởi động và dừng năm service. Kết quả nằm ở `artifacts/integration-results.json`. Xem [hướng dẫn vận hành](operations.md) khi có đơn đang chờ bù trừ hoặc sự kiện bị chuyển vào DLQ.

## Phạm vi thanh toán

Provider mô phỏng lưu giao dịch vào `ProviderOperations` bằng transaction riêng. Khóa `charge:{orderId}` và `refund:{orderId}` giúp tránh ghi trùng. Các kịch bản gồm thành công, thất bại, timeout, thành công muộn và hoàn tiền thất bại. Khi kết quả chưa rõ, Payment tiếp tục đối soát.

Tích hợp thật cần hỗ trợ tra cứu giao dịch, chống thu tiền hai lần và xác nhận hủy hoặc hoàn tiền. Hệ thống hiện chưa kết nối ngân hàng, ví, webhook hay quy trình chốt ca tiền mặt.
