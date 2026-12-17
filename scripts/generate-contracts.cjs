// Language-neutral schema is generated deterministically; generated files are committed.
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '..');
const utc = {
  type: 'string',
  format: 'date-time',
  pattern: '^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}([.][0-9]+)?(Z|[+]00:00)$',
};
const str = { type: 'string', minLength: 1, maxLength: 200 };
const obj = (properties, required = Object.keys(properties)) => ({
  type: 'object',
  properties,
  required,
  additionalProperties: false,
});
const money = obj({
  amountMinor: { type: 'string', pattern: '^(0|[1-9][0-9]{0,14})$' },
  currency: { const: 'VND' },
});
const item = obj({ dishId: str, quantity: { type: 'integer', minimum: 1, maximum: 100 } });
const items = { type: 'array', minItems: 1, maxItems: 50, items: item };
const snapshot = {
  type: 'array',
  minItems: 1,
  maxItems: 50,
  items: obj({
    dishId: str,
    name: str,
    quantity: { type: 'integer', minimum: 1, maximum: 100 },
    unitPrice: money,
  }),
};
const orderId = { orderId: str };
const reason = { ...orderId, reason: str };
const payment = { ...orderId, reservationId: str, money, paymentId: str };
const events = {
  IdentityRegistered: [
    'auth-service',
    ['user-service'],
    obj({ identityId: str, phone: str, displayName: { type: 'string', maxLength: 200 } }),
  ],
  UserProfileCreated: ['user-service', ['auth-service'], obj({ identityId: str })],
  OrderCreated: [
    'order-service',
    ['restaurant-service'],
    obj({
      ...orderId,
      restaurantId: str,
      items,
      fulfillment: { enum: ['DINE_IN', 'DELIVERY'] },
      paymentMethod: { enum: ['CASH', 'ONLINE'] },
      deadline: utc,
    }),
  ],
  RestaurantOrderAccepted: [
    'restaurant-service',
    ['order-service', 'payment-service'],
    obj({
      ...orderId,
      restaurantId: str,
      reservationId: str,
      items: snapshot,
      money,
      paymentMethod: { enum: ['CASH', 'ONLINE'] },
      deadline: utc,
    }),
  ],
  RestaurantOrderRejected: ['restaurant-service', ['order-service'], obj(reason)],
  PaymentSucceeded: ['payment-service', ['order-service'], obj(payment)],
  PaymentFailed: ['payment-service', ['order-service'], obj(reason)],
  PaymentUncertain: ['payment-service', ['order-service'], obj(reason)],
  OrderConfirmed: ['order-service', ['restaurant-service'], obj(orderId)],
  OrderCancellationRequested: [
    'order-service',
    ['restaurant-service', 'payment-service'],
    obj(reason),
  ],
  ReservationReleased: ['restaurant-service', ['order-service'], obj(orderId)],
  PaymentCompensated: ['payment-service', ['order-service'], obj(orderId)],
  PaymentCompensationPending: ['payment-service', ['order-service'], obj(reason)],
  OrderCancelled: ['order-service', ['restaurant-service', 'payment-service'], obj(reason)],
};
const effects = {
  IdentityRegistered: 'Create profile once by identity ID',
  UserProfileCreated: 'Mark profile synchronization in Auth',
  OrderCreated: 'Validate catalog and hold stock',
  RestaurantOrderAccepted: 'Store validated snapshot; create payment intent',
  RestaurantOrderRejected: 'Start cancellation with REJECTED target',
  PaymentSucceeded: 'Confirm eligible pending order or compensate late success',
  PaymentFailed: 'Start cancellation after definitive failure',
  PaymentUncertain: 'Keep pending and reconcile',
  OrderConfirmed: 'Commit held reservation',
  OrderCancellationRequested: 'Release stock; void or refund payment',
  ReservationReleased: 'Acknowledge restaurant obligation',
  PaymentCompensated: 'Acknowledge financial obligation',
  PaymentCompensationPending: 'Keep cancellation incomplete',
  OrderCancelled: 'Terminal fact after both obligations are acknowledged',
};
const envelope = {
  eventId: str,
  eventType: str,
  eventVersion: { const: 1 },
  occurredAt: utc,
  producer: str,
  correlationId: str,
  causationId: { type: ['string', 'null'], maxLength: 200 },
  sagaId: { type: ['string', 'null'], maxLength: 200 },
  aggregateId: str,
};
const schema = {
  $schema: 'http://json-schema.org/draft-07/schema#',
  $id: 'https://grabfood.local/contracts/event-v1.json',
  oneOf: Object.entries(events).map(([name, [producer, , payload]]) =>
    obj({
      ...envelope,
      eventType: { const: name },
      producer: { const: producer },
      sagaId:
        name === 'IdentityRegistered' || name === 'UserProfileCreated' ? { type: 'null' } : str,
      payload,
    }),
  ),
};
const write = (file, data) => {
  fs.mkdirSync(path.dirname(path.join(root, file)), { recursive: true });
  fs.writeFileSync(path.join(root, file), data);
};
write('contracts/event.schema.json', JSON.stringify(schema, null, 2) + '\n');
const subscriptions = {};
for (const [event, [, consumers]] of Object.entries(events))
  for (const consumer of consumers) (subscriptions[consumer] ??= []).push(event);
write(
  'contracts/topology.json',
  JSON.stringify({ exchange: 'grabfood.events.v1', subscribers: subscriptions }, null, 2) + '\n',
);

function ts(s) {
  if (s.const !== undefined) return JSON.stringify(s.const);
  if (s.enum) return s.enum.map(JSON.stringify).join(' | ');
  if (Array.isArray(s.type)) return s.type.map((t) => ts({ ...s, type: t })).join(' | ');
  if (s.type === 'object')
    return (
      '{ ' +
      Object.entries(s.properties)
        .map(([k, v]) => k + ': ' + ts(v))
        .join('; ') +
      ' }'
    );
  if (s.type === 'array') return '(' + ts(s.items) + ')[]';
  return { integer: 'number', null: 'null' }[s.type] || s.type;
}
write(
  'contracts/typescript/events.ts',
  '// Generated by scripts/generate-contracts.cjs\nexport interface EventPayloads {\n' +
    Object.entries(events)
      .map(([n, [, , p]]) => `  ${n}: ${ts(p)};`)
      .join('\n') +
    '\n}\nexport type IntegrationEvent<K extends keyof EventPayloads = keyof EventPayloads> = { eventId: string; eventType: K; eventVersion: 1; occurredAt: string; producer: string; correlationId: string; causationId: string | null; sagaId: string | null; aggregateId: string; payload: EventPayloads[K] };\n',
);

function cs(s) {
  if (s.type === 'integer') return 'int';
  if (s.type === 'array') return s === items ? 'RequestedItem[]' : 'PricedItem[]';
  if (s === money) return 'Money';
  return 'string';
}
write(
  'shared/GrabFood.Contracts/Payloads.cs',
  '// Generated by scripts/generate-contracts.cjs\nnamespace GrabFood.Contracts;\npublic record Money(string AmountMinor, string Currency);\npublic record RequestedItem(string DishId, int Quantity);\npublic record PricedItem(string DishId, string Name, int Quantity, Money UnitPrice);\n' +
    Object.entries(events)
      .map(
        ([n, [, , p]]) =>
          `public record ${n}(${Object.entries(p.properties)
            .map(([k, v]) => cs(v) + ' ' + k[0].toUpperCase() + k.slice(1))
            .join(', ')});`,
      )
      .join('\n') +
    '\n',
);
write(
  'contracts/README.md',
  '# Integration events v1\n\nJSON UTF-8, camelCase, UTC ISO 8601, IDs string (ObjectId is not Guid), VND integer minor units as decimal strings (VND exponent 0). All payload fields required. eventId stays unchanged on transport retry, new business events get new IDs. sagaId/aggregateId/orderId agree for order events. Consumer validates schema, producer, version and semantic IDs before local transaction. No Nest/MassTransit transport envelope.\n\n| Event / routing key (`.v1`) | Producer | Subscribers | Payload | Effect |\n|---|---|---|---|---|\n' +
    Object.entries(events)
      .map(
        ([n, [p, c, s]]) =>
          `| ${n}.v1 | ${p} | ${c.join(', ')} | ${Object.keys(s.properties).join(', ')} | ${effects[n]} |`,
      )
      .join('\n') +
    '\n\nEach subscriber owns a durable quorum main/retry/DLQ queue. Replicas share its main queue. Every publisher declares the entire versioned topology before publishing. Retry/DLQ transfer uses mandatory publish + confirms before ACK, with no dependency on unsafe default DLX forwarding. Retry pump preserves event bytes and absolute due time. Local single broker cannot tolerate permanent disk loss. Event authentication relies on broker ACL/network isolation; producer field validation alone is not cryptographic authentication.\n',
);
