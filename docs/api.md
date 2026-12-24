# API GrabFood Mini

[Cổng của từng service](../README.md#tìm-mã-nguồn) có thể tùy chỉnh qua `.env.local`. Gửi JSON với `Content-Type: application/json`. Với API cần đăng nhập, dùng `Authorization: Bearer <accessToken>`.

## Đặt món

Gửi yêu cầu tới Order tại cổng 3002. Thay các ID trong ví dụ bằng dữ liệu có trong Restaurant.

```http
POST /api/v1/orders HTTP/1.1
Authorization: Bearer <accessToken>
Content-Type: application/json
Idempotency-Key: demo-ban-05-001

{
  "restaurantId": "1",
  "tableId": "05",
  "fulfillment": "DINE_IN",
  "paymentMethod": "CASH",
  "items": [
    { "dishId": "12", "quantity": 2 }
  ]
}
```

- Giữ nguyên `Idempotency-Key` khi gửi lại cùng yêu cầu. Mỗi đơn mới dùng một khóa mới. Một khóa đi kèm hai nội dung khác nhau sẽ trả HTTP 409.
- `fulfillment` nhận `DINE_IN` hoặc `DELIVERY`. Ăn tại quán cần `tableId`. `paymentMethod` nhận `CASH` hoặc `ONLINE`.
- ID món là chuỗi. Tên trường cũ `menuItemId` vẫn được chấp nhận. Giá do Restaurant tính theo VND nguyên.
- HTTP 202 trả về `orderId` và trạng thái đơn. Dùng `GET /api/v1/orders/{id}` để theo dõi [trạng thái](saga.md). Chỉ chủ đơn hoặc admin được xem chi tiết và yêu cầu hủy.

| Phương thức | Đường dẫn | Mục đích |
| --- | --- | --- |
| GET | `/api/v1/orders` | Tối đa 100 đơn gần nhất của tài khoản customer hoặc admin |
| GET | `/api/v1/orders/{id}` | Tra cứu một đơn |
| POST | `/api/v1/orders/{id}/cancel` | Yêu cầu hủy. Đơn đã `CONFIRMED` không thể hủy bằng API này |

## Tài khoản và hồ sơ

| Service | Phương thức và đường dẫn | Dữ liệu |
| --- | --- | --- |
| Auth | `POST /auth/register` | `phone`, `password`, tùy chọn `username`, `email`. Tạo customer, trả cả `id` và `_id` |
| Auth | `POST /auth/login` | `phone`, `password`. Trả `accessToken`, `refreshToken` |
| Auth | `POST /auth/refresh` | Gửi `refreshToken`, lưu cặp token mới |
| Auth | `POST /auth/logout` | Thu hồi `refreshToken`. Access token đã cấp còn hiệu lực đến khi hết hạn |
| Auth | `POST /auth/qr` | Admin gửi `restaurantId`, `tableId` để tạo QR có hạn 24 giờ |
| Auth | `POST /auth/guest` | Gửi `qrToken` để nhận quyền khách tại bàn trong 4 giờ |
| User | `GET /api/v1/users/me` | Đọc hồ sơ trong `data.profile` |
| User | `PUT /api/v1/users/me` | Cập nhật `fullName`, `address`, `avatar` |

Khách dùng QR chỉ được đặt `DINE_IN` và `CASH` đúng nhà hàng, đúng bàn. Khách không có danh sách lịch sử đơn.

User tạo hồ sơ sau khi nhận `IdentityRegistered`. Nếu nhận HTTP 202 với `PROFILE_PENDING`, chờ theo header `Retry-After` rồi thử lại.

JWT dùng RS256 với `sub`, `role`, `permissions`, `purpose=access`. Issuer mặc định là `grabfood-auth`, audience là `grabfood-api`. Access token tài khoản có hạn 15 phút. Sau khi chuyển từ token HMAC cũ, người dùng cần đăng nhập lại.

## Thực đơn

Restaurant cung cấp CRUD tại `/api/Restaurants`, `/api/Menus`, `/api/Categories` và `/api/Dishes`. Có thể đọc công khai. Thao tác ghi cần admin.

Dùng `GET /api/Menus/{id}/full` để đọc menu gồm danh mục và món. ID trong API Restaurant là số nguyên. Xóa món đặt `IsAvailable=false` để hệ thống có thể hoàn lại tồn kho cho đơn đang xử lý.

## Thanh toán mô phỏng

Ứng dụng theo dõi kết quả qua Order. `POST /api/v1/payments` cũ trả HTTP 409 cho customer và admin. Payment nhận số tiền từ sự kiện `RestaurantOrderAccepted`. Với `CASH`, thành công nghĩa là hệ thống chấp nhận hình thức thanh toán, chưa xác nhận đã thu tiền.

| API quản trị | Mục đích |
| --- | --- |
| `GET /api/v1/payments/{orderId}` | Xem trạng thái và số lần thử hoàn tiền |
| `POST /api/v1/payments/{orderId}/retry-compensation` | Thử lại sau khi xử lý nguyên nhân hoàn tiền thất bại |
| `PUT /api/v1/payments/mock/scenarios/{orderId}` | Đặt [kịch bản mô phỏng](operations.md) khi bật `MOCK_CONTROL_ENABLED=true` |
