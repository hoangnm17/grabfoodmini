# Integration events v1

JSON UTF-8, camelCase, UTC ISO 8601, IDs string (ObjectId is not Guid), VND integer minor units as decimal strings (VND exponent 0). All payload fields required. eventId stays unchanged on transport retry, new business events get new IDs. sagaId/aggregateId/orderId agree for order events. Consumer validates schema, producer, version and semantic IDs before local transaction. No Nest/MassTransit transport envelope.

| Event / routing key (`.v1`) | Producer | Subscribers | Payload | Effect |
|---|---|---|---|---|
| IdentityRegistered.v1 | auth-service | user-service | identityId, phone, displayName | Create profile once by identity ID |
| UserProfileCreated.v1 | user-service | auth-service | identityId | Mark profile synchronization in Auth |
| OrderCreated.v1 | order-service | restaurant-service | orderId, restaurantId, items, fulfillment, paymentMethod, deadline | Validate catalog and hold stock |
| RestaurantOrderAccepted.v1 | restaurant-service | order-service, payment-service | orderId, restaurantId, reservationId, items, money, paymentMethod, deadline | Store validated snapshot; create payment intent |
| RestaurantOrderRejected.v1 | restaurant-service | order-service | orderId, reason | Start cancellation with REJECTED target |
| PaymentSucceeded.v1 | payment-service | order-service | orderId, reservationId, money, paymentId | Confirm eligible pending order or compensate late success |
| PaymentFailed.v1 | payment-service | order-service | orderId, reason | Start cancellation after definitive failure |
| PaymentUncertain.v1 | payment-service | order-service | orderId, reason | Keep pending and reconcile |
| OrderConfirmed.v1 | order-service | restaurant-service | orderId | Commit held reservation |
| OrderCancellationRequested.v1 | order-service | restaurant-service, payment-service | orderId, reason | Release stock; void or refund payment |
| ReservationReleased.v1 | restaurant-service | order-service | orderId | Acknowledge restaurant obligation |
| PaymentCompensated.v1 | payment-service | order-service | orderId | Acknowledge financial obligation |
| PaymentCompensationPending.v1 | payment-service | order-service | orderId, reason | Keep cancellation incomplete |
| OrderCancelled.v1 | order-service | restaurant-service, payment-service | orderId, reason | Terminal fact after both obligations are acknowledged |

Each subscriber owns a durable quorum main/retry/DLQ queue. Replicas share its main queue. Every publisher declares the entire versioned topology before publishing. Retry/DLQ transfer uses mandatory publish + confirms before ACK, with no dependency on unsafe default DLX forwarding. Retry pump preserves event bytes and absolute due time. Local single broker cannot tolerate permanent disk loss. Event authentication relies on broker ACL/network isolation; producer field validation alone is not cryptographic authentication.
