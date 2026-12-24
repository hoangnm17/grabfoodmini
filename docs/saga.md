# Choreography và invariants

Không orchestrator, không Rabbit RPC. Order sở hữu đơn và quan sát các event kết quả; Restaurant sở hữu giá và stock; Payment sở hữu giao dịch provider. Auth/User không tham gia đặt món.

| Entity / trạng thái | Event / điều kiện | Kết quả |
|---|---|---|
| Order PENDING | RestaurantOrderAccepted | lưu snapshot giá do Restaurant xác minh; vẫn PENDING |
| Order PENDING | PaymentSucceeded, cùng reservation/amount đã xác minh, chưa deadline | CONFIRMED + OrderConfirmed |
| Order PENDING | RestaurantOrderRejected | bắt đầu CANCELLING, terminal đích REJECTED; yêu cầu mọi nghĩa vụ bù trừ |
| Order PENDING | PaymentFailed / timeout đơn / user cancel | CANCELLING + OrderCancellationRequested |
| Order CANCELLING | ReservationReleased + PaymentCompensated | CANCELLED hoặc REJECTED + OrderCancelled |
| Order CANCELLING / CANCELLED / REJECTED | PaymentSucceeded muộn | không confirm; tiếp tục yêu cầu compensation |
| Restaurant chưa có reservation | OrderCancellationRequested đến trước | lưu tombstone RELEASED + ReservationReleased; OrderCreated đến sau không trừ stock |
| Restaurant HELD | OrderConfirmed | COMMITTED, không hoàn stock |
| Restaurant HELD | OrderCancellationRequested | hoàn stock đúng một lần + RELEASED |
| Payment chưa có request | OrderCancellationRequested | tombstone có CancelRequested, kết thúc khi chắc chắn chưa có charge |
| Payment READY/UNKNOWN | worker, không có DB transaction quanh provider | stable charge key; UNKNOWN được đối soát, không phát PaymentFailed |
| Payment SUCCEEDED + CancelRequested | worker | stable refund key; REFUND_PENDING cho đến provider xác nhận |
| Payment refund lỗi | retry hữu hạn | COMPENSATION_PENDING; không phát PaymentCompensated sai |

Order luôn chờ **cả hai** acknowledgement của Restaurant và Payment khi hủy. Payment không xác nhận nghĩa vụ hoàn tất nếu charge đang thực hiện/UNKNOWN hoặc refund chưa thành công. Mỗi service giữ cancellation tombstone để chống đảo thứ tự. Payment worker claim lease trước external call; completion merge với trạng thái cancel mới nhất dưới khóa DB. Refund retry cạn giữ pending để admin đối soát/retry; không tự đổi thành hủy xong. Deadline, retry, lease và kết quả mock provider đều lưu SQL. Restaurant giữ stock hiện có của repository, không thêm Inventory Service. COMMITTED order không hỗ trợ hủy sau xác nhận trong phạm vi API này.

```mermaid
sequenceDiagram
  participant F as React
  participant O as Order + SQL
  participant B as RabbitMQ
  participant R as Restaurant + SQL
  participant P as Payment + SQL
  F->>O: POST order + Idempotency-Key
  O-->>F: 202 orderId, PENDING
  O->>B: OrderCreated (outbox)
  B->>R: validate + reserve stock + inbox
  R->>B: RestaurantOrderAccepted (snapshot, VND minor string)
  B->>O: snapshot
  B->>P: durable payment intent
  P->>P: provider outside transaction, stable key
  P->>B: PaymentSucceeded / PaymentUncertain
  B->>O: result (defer confirm until snapshot exists)
  O->>B: OrderConfirmed
  B->>R: commit reservation
  F->>O: GET order (ownership)
```

```mermaid
sequenceDiagram
  participant O as Order
  participant B as RabbitMQ
  participant R as Restaurant
  participant P as Payment
  O->>B: OrderCancellationRequested
  B->>R: release or cancellation tombstone
  R->>B: ReservationReleased
  B->>P: persist cancel flag
  P->>P: reconcile UNKNOWN; refund if charged
  P->>B: PaymentCompensationPending (refund failure)
  P->>B: PaymentCompensated (only confirmed obligation)
  B->>O: both acknowledgements
  O->>B: OrderCancelled
  Note over O: late success never confirms a cancelling/terminal order
```

## Đồng bộ profile

IdentityRegistered chứa identityId/phone/displayName; User tạo idempotently và phát UserProfileCreated. Auth chỉ lưu profileSyncedAt. GET/PUT profile trả 202 + Retry-After nếu inbox chưa xử lý. Account có thể login trước khi có profile. Bootstrap tài khoản cũ dùng backfill outbox; không để User query Auth DB. Profile import chỉ chạy bởi operator trên export, không phải runtime integration.
