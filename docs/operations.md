# Vận hành và recovery

## Messaging guarantee

Topic exchange `grabfood.events.v1`, routing `{EventType}.v1`, mỗi subscriber một main quorum queue và `.retry`/`.dlq`. Replica cùng subscriber dùng chung queue. Tất cả publisher khai báo toàn bộ topology trước publish, durable queues, persistent JSON UTF-8, confirms và mandatory. .NET dùng RabbitMQ.Client raw serializer; Nest dùng amqplib raw serializer, không có framework transport envelope.

Consumer ACK sau commit nghiệp vụ+inbox+outbox. Unique key `(Consumer,EventId)` ở SQL và `_id=consumer:eventId` ở Mongo. Business keys độc lập: request owner+Idempotency-Key hash, orderId reservation/payment, provider charge/refund key. SQL Saga transitions chạy dưới transaction-owned applock theo aggregateId và READ COMMITTED; stock dùng HOLDLOCK riêng, rowversion bảo vệ các entities cần concurrency. Stock đọc dưới ordered update locks và giảm trong cùng transaction reservation.

Outbox claim có lease, SQL claim dùng READ COMMITTED + READCOMMITTEDLOCK để hoạt động cả với RCSI và connection pool đã dùng SERIALIZABLE. Chỉ đánh dấu SentAt sau confirm, mandatory return được coi là lỗi. Crash giữa publish và SentAt tạo duplicate với cùng eventId. Không tuyên bố exactly-once; đây là at-least-once transport với idempotent business effects.

Retry consumer lỗi tối đa 4 lần, exponential delay 2/4/8/16 giây (cấu hình RabbitMQ:MaxRetries). Handoff main -> retry/DLQ và retry -> main đều publish persistent, mandatory, **đợi confirm trước ACK**. Không dựa vào DLX classic mặc định có thể mất message. Retry pump manual ACK, prefetch=1, due time tuyệt đối trong header; reconnect giữ bytes và count. Main prefetch mặc định 8; dispatch tuần tự trong một replica, scale bằng replica cùng queue. Retry queue có head-of-line blocking được chấp nhận cho local; production tải cao nên dùng nhiều buckets hoặc scheduler bền vững, giữ guarantee handoff này.

Reconnect loop có backoff 1..30 giây, khai báo lại topology/consumer. Graceful shutdown hủy consumer, đóng channels; unacked delivery quay lại queue. Outbox lease mặc định 60 giây, test dùng 3 giây. Publisher đang giữ lease quá lâu có thể gây duplicate; inbox/business keys vẫn bắt buộc. Local broker/replica set một node không bảo đảm chịu mất disk; production cần quorum/replication, backup và ACL/TLS riêng cho producer/subscriber. `producer` trong schema không thay thế ACL.

## Kiểm tra tồn đọng

Chạy trong **database của từng service**, không xây runtime query xuyên DB:

```sql
SELECT COUNT(*) AS Pending, MIN(CreatedAt) AS Oldest FROM OutboxMessages WHERE SentAt IS NULL;
SELECT TOP (50) Id, CreatedAt, Attempts, LeaseUntil FROM OutboxMessages WHERE SentAt IS NULL ORDER BY CreatedAt;
SELECT Consumer, COUNT(*) AS Processed FROM InboxMessages GROUP BY Consumer;
-- Order DB
SELECT Id, Status, Reason, Deadline, RestaurantReleased, PaymentReleased FROM Orders WHERE Status='CANCELLING';
-- Payment DB
SELECT OrderId, State, CancelRequested, NextAttemptAt, RefundAttempts, LeaseUntil FROM Payments WHERE State IN ('UNKNOWN','COMPENSATION_PENDING','REFUND_PENDING');
-- Restaurant DB
SELECT * FROM OrderReservation WHERE State='HELD';
SELECT Id, StockQuantity FROM Dishes WHERE StockQuantity < 0;
```

Auth Mongo: `db.outbox_v1.countDocuments({sentAt:null})`, `db.outbox_v1.find({sentAt:null},{body:0})`, `db.inbox_v1.countDocuments({})`. Không log hoặc xuất account/password/session vào event hoặc log vận hành.

Management UI local: [RabbitMQ](http://localhost:15672). Xem ready/unacked/redelivered của main/retry/DLQ. Log .NET có service/eventId/orderId/sagaId/correlationId/retryCount; Nest outbox có service/eventId/correlationId/sagaId/retryCount. API create trả orderId để tra các event cùng saga.

## Replay và compensation

1. Xác định root cause/schema version/DB outage, sửa trước replay.
2. Dùng `RABBITMQ_URI` tới đúng broker rồi `node scripts/replay-dlq.cjs user-service 1`. Tăng số lượng có kiểm soát, tối đa 1000/lần. Script chuyển bytes nguyên vẹn, giữ eventId, confirms trước ACK; retry-count được reset rõ ràng cho lần replay của operator.
3. Event đã commit sẽ bị inbox bỏ qua. Nếu schema/business data hỏng cần event mới sửa đúng nghiệp vụ với eventId mới, không sửa tùy tiện event đã xử lý hoặc xóa inbox để chạy lại side effects.
4. Order CANCELLING phải chờ cả ReservationReleased và PaymentCompensated. Payment UNKNOWN tiếp tục query, không chuyển FAILED khi chỉ timeout. Refund lỗi 4 lần giữ COMPENSATION_PENDING. Sau khi sửa provider, admin POST `/api/v1/payments/{orderId}/retry-compensation`; chỉ provider xác nhận refund/void mới phát acknowledgement.
5. Mock test control: PUT `/api/v1/payments/mock/scenarios/{orderId}` `{mode:success|failure|timeout|late-success|refund-failure}` khi cờ bật và có admin. Đây không phải production payment API.

Không dùng `docker compose down -v`, drop DB, truncate inbox hoặc sửa SentAt để làm mất audit trail. `docker compose stop` chỉ dừng container, giữ dữ liệu. Không tự xóa dữ liệu test; operator có thể quyết định retention sau.
