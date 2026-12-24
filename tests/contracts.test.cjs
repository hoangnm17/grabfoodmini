const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { spawnSync } = require('node:child_process');
const path = require('node:path');
const Ajv = require('ajv');
const formats = require('ajv-formats');
const schema = require('../contracts/event.schema.json');
const ajv = new Ajv({ strict: false });
formats(ajv);
const validate = ajv.compile(schema);
const parseEvent =
  require('../services/auth-service/dist/services/auth-service/src/infrastructure/events.js').parseEvent;
const identity = {
  eventId: 'contract-event-1',
  eventType: 'IdentityRegistered',
  eventVersion: 1,
  occurredAt: new Date().toISOString(),
  producer: 'auth-service',
  correlationId: 'correlation-1',
  causationId: null,
  sagaId: null,
  aggregateId: '65b79129e593d902df998001',
  payload: {
    identityId: '65b79129e593d902df998001',
    phone: '0901234567',
    displayName: 'Nguyễn An',
  },
};

test('Nest serializer accepts language-neutral envelope and rejects unsupported versions/secrets', () => {
  assert.deepEqual(parseEvent(Buffer.from(JSON.stringify(identity))), identity);
  assert.equal(validate({ ...identity, eventVersion: 2 }), false);
  assert.equal(
    validate({ ...identity, payload: { ...identity.payload, password: 'secret' } }),
    false,
  );
  assert.throws(() =>
    parseEvent(Buffer.from(JSON.stringify({ ...identity, aggregateId: 'wrong' }))),
  );
  assert.equal(validate({ message: identity }), false);
  assert.equal(validate({ ...identity, occurredAt: '2026-10-28T07:00:00+07:00' }), false);
});

test('Nest -> C# parser -> C# serializer -> Nest parser preserves ObjectId, Unicode and envelope', () => {
  const dll = path.resolve('tests/DomainTests/bin/Debug/net10.0/DomainTests.dll');
  assert.ok(fs.existsSync(dll), 'Build DomainTests first');
  const process = spawnSync('dotnet', [dll, 'roundtrip'], {
    encoding: 'utf8',
    input: JSON.stringify(identity) + '\n',
  });
  assert.equal(process.status, 0, process.stderr);
  const [same, profile] = process.stdout
    .trim()
    .split(/\r?\n/)
    .map((s) => parseEvent(Buffer.from(s)));
  assert.equal(Date.parse(same.occurredAt), Date.parse(identity.occurredAt));
  assert.deepEqual({ ...same, occurredAt: identity.occurredAt }, identity);
  assert.equal(profile.eventType, 'UserProfileCreated');
  assert.equal(profile.aggregateId, identity.aggregateId);
  assert.equal(profile.causationId, identity.eventId);
});

test('money uses integer strings, currency and bounded quantities', () => {
  const accepted = {
    ...identity,
    eventType: 'RestaurantOrderAccepted',
    producer: 'restaurant-service',
    aggregateId: 'order-1',
    sagaId: 'order-1',
    payload: {
      orderId: 'order-1',
      restaurantId: '1',
      reservationId: 'reservation:order-1',
      items: [
        {
          dishId: '1',
          name: 'Phở',
          quantity: 1,
          unitPrice: { amountMinor: '10000', currency: 'VND' },
        },
      ],
      money: { amountMinor: '10000', currency: 'VND' },
      paymentMethod: 'ONLINE',
      deadline: new Date(Date.now() + 60000).toISOString(),
    },
  };
  assert.equal(validate(accepted), true, ajv.errorsText(validate.errors));
  assert.equal(
    validate({
      ...accepted,
      payload: { ...accepted.payload, money: { amountMinor: 10000, currency: 'VND' } },
    }),
    false,
  );
  assert.equal(
    validate({
      ...accepted,
      payload: { ...accepted.payload, money: { amountMinor: '0.1', currency: 'VND' } },
    }),
    false,
  );
});
