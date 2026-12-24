# GrabFood Mini Backend

Hệ thống đặt món gồm năm service. Order nhận đơn, Restaurant kiểm tra giá và giữ món, Payment mô phỏng thanh toán. Các service đồng bộ kết quả qua RabbitMQ. Mỗi service quản lý dữ liệu riêng.

## Bắt đầu

Mở [GrabFood.slnx](GrabFood.slnx) trong Visual Studio hoặc mở thư mục `grabfood-microservices` trong trình soạn thảo. Chạy các lệnh sau tại thư mục chứa README này, với Node.js và Docker Compose đã cài đặt.

```powershell
node scripts/init-local.cjs
docker compose --env-file .env.local up -d --build
docker compose --env-file .env.local ps
```

Lệnh đầu tạo `.env.local` và khóa JWT nếu chưa có. Các service cung cấp `/health/live` và `/health/ready`. Có thể [kiểm tra Order](http://localhost:3002/health/ready) sau khi các container khởi động.

## Tìm mã nguồn

| Service | Cổng local | Nhiệm vụ | Điểm khởi chạy |
| --- | ---: | --- | --- |
| Auth | 3107 | Đăng nhập, đăng ký và QR tại bàn | [main.ts](services/auth-service/src/main.ts) |
| User | 3003 | Hồ sơ khách hàng | [Program.cs](services/user-service/Program.cs) |
| Restaurant | 3001 | Nhà hàng, thực đơn, giá và tồn kho | [Program.cs](services/restaurant-service/Program.cs) |
| Order | 3002 | Tạo, theo dõi và hủy đơn | [Program.cs](services/order-service/Program.cs) |
| Payment | 3004 | Mô phỏng thanh toán và hoàn tiền | [Program.cs](services/payment-service/Program.cs) |

Auth dùng NestJS, TypeScript và MongoDB. Bốn service còn lại dùng ASP.NET Core 10, EF Core và SQL Server. Trong mỗi service .NET, `Api` tiếp nhận HTTP, `Application` xử lý nghiệp vụ, `Domain` định nghĩa đối tượng và quy tắc, `Infrastructure` kết nối cơ sở dữ liệu và chạy tác vụ nền.

## Đọc luồng đặt món

1. [OrderEndpoints](services/order-service/Api/OrderEndpoints.cs) nhận yêu cầu. [OrderUseCases](services/order-service/Application/OrderUseCases.cs) tạo đơn và phát `OrderCreated`.
2. [ReservationUseCases](services/restaurant-service/Application/Reservations/ReservationUseCases.cs) kiểm tra và giữ món theo giá của nhà hàng.
3. [PaymentUseCases](services/payment-service/Application/PaymentUseCases.cs) xử lý kết quả thanh toán. Provider hiện tại là [bản mô phỏng](services/payment-service/Infrastructure/MockPaymentProvider.cs).
4. [OrderEvents](services/order-service/Application/OrderEvents.cs) tổng hợp kết quả để xác nhận đơn hoặc chờ hoàn tồn kho và xử lý thanh toán khi hủy.

## Build và kiểm thử

Cần .NET SDK 10 và Node.js để chạy trực tiếp trên máy. Solution bao gồm các service .NET, thư viện dùng chung, DomainTests và ProfileImport.

```powershell
npm ci
npm run build
dotnet build GrabFood.slnx -m:1
dotnet run --project tests/DomainTests --no-build
npm test
```

## Tài liệu

- [API và ví dụ đặt món](docs/api.md)
- [Chạy local, build Docker, migrations và kiểm thử tích hợp](docs/development.md)
- [Sơ đồ Saga và trạng thái đơn](docs/saga.md)
- [Danh sách sự kiện RabbitMQ](contracts/README.md) và [mã truyền nhận](shared/GrabFood.Messaging/)
- [Vận hành, retry và xử lý sự cố](docs/operations.md)
- [Chuyển dữ liệu cũ](docs/data-migration.md) và [lịch sử chuyển kiến trúc](docs/migration-plan.md)
