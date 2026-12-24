// Real RabbitMQ + MongoDB replica set + SQL Server. Unique test data; never drops databases/volumes.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const { spawnSync } = require('node:child_process');
const mongoose = require('mongoose');
const amqp = require('amqplib');
const jwt = require('jsonwebtoken');
const { createRuntime } = require('../scripts/local-runtime.cjs');
const { conf, compose, sql, pause, until, request, ready } = require('./helpers.cjs');
const {
  parseEvent,
} = require('../services/auth-service/dist/services/auth-service/src/infrastructure/events.js');
const tag = crypto.randomBytes(6).toString('hex');
const results = [];
const observed = [];
const infrastructure = {};
const runtime = createRuntime();
let mongo, broker, channel;
let token, admin, owner, rid, did;
const quote = (s) => "N'" + String(s).replaceAll("'", "''") + "'";
const scalar = (db, query) => Number(sql(db, query));
const orderState = (id) => sql('GrabFoodOrder', `SELECT Status FROM Orders WHERE Id=${quote(id)}`);
const paymentState = (id) =>
  sql('GrabFoodPayment', `SELECT State FROM Payments WHERE OrderId=${quote(id)}`);
const stock = (id) =>
  scalar('RestaurantDb', `SELECT StockQuantity FROM Dishes WHERE Id=${Number(id)}`);
const body = (dish = did, quantity = 1) => ({
  restaurantId: String(rid),
  fulfillment: 'DELIVERY',
  paymentMethod: 'ONLINE',
  items: [{ menuItemId: String(dish), quantity, price: 0 }],
  total: 0,
});

async function check(name, action) {
  const start = Date.now();
  try {
    await action();
    results.push({ name, status: 'PASS', durationMs: Date.now() - start });
    console.log('PASS ' + name);
  } catch (e) {
    results.push({ name, status: 'FAIL', error: e.message, durationMs: Date.now() - start });
    throw e;
  }
}

async function create(input = body(), key = crypto.randomUUID(), auth = token) {
  const r = await request('order', '/api/v1/orders', {
    method: 'POST',
    body: input,
    token: auth,
    key,
  });
  assert.equal(r.status, 202, JSON.stringify(r));
  return r.body.orderId;
}

async function cancel(id) {
  const r = await request('order', `/api/v1/orders/${id}/cancel`, { method: 'POST', token });
  assert.equal(r.status, 202, JSON.stringify(r));
}

async function state(id, expected, timeout = 45000) {
  return until(() => orderState(id) === expected, `${id} -> ${expected}`, timeout);
}

async function publish(e, queue) {
  await new Promise((res, rej) =>
    channel.publish(
      queue ? '' : 'grabfood.events.v1',
      queue || e.eventType + '.v1',
      Buffer.from(JSON.stringify(e)),
      { persistent: true, mandatory: true, contentType: 'application/json', messageId: e.eventId },
      (err) => (err ? rej(err) : res()),
    ),
  );
}

function envelope(type, producer, id, payload, saga = true) {
  return {
    eventId: crypto.randomUUID(),
    eventType: type,
    eventVersion: 1,
    occurredAt: new Date().toISOString(),
    producer,
    correlationId: crypto.randomUUID(),
    causationId: null,
    sagaId: saga ? id : null,
    aggregateId: id,
    payload,
  };
}

async function withScenario(mode, action) {
  await runtime.stop('payment');
  let id;
  try {
    id = await create();
    await until(
      () =>
        sql('RestaurantDb', `SELECT State FROM OrderReservation WHERE OrderId=${quote(id)}`) ===
        'HELD',
      'reservation before payment',
    );
    sql(
      'GrabFoodPayment',
      `INSERT INTO MockScenarios(OrderId,Mode) VALUES(${quote(id)},${quote(mode)})`,
    );
  } finally {
    runtime.start('payment', {
      MOCK_CONTROL_ENABLED: 'true',
      RabbitMQ__MaxRetries: '2',
      Outbox__LeaseSeconds: '3',
    });
    await ready('payment');
  }
  await action(id);
  return id;
}

async function register() {
  const phone = '09' + crypto.randomInt(100000000, 999999999);
  const password = 'GrabFood-test!' + tag;
  const r = await request('auth', '/auth/register', {
    method: 'POST',
    body: { phone, password, username: 'Nguyễn ' + tag, role: 'admin' },
  });
  assert.equal(r.status, 201, JSON.stringify(r));
  assert.equal(r.body.role, 'customer');
  const login = await request('auth', '/auth/login', { method: 'POST', body: { phone, password } });
  assert.equal(login.status, 200);
  return { phone, password, id: r.body.id, ...login.body };
}

async function fault(service, point, action) {
  await until(
    () => scalar('GrabFoodUser', 'SELECT COUNT(*) FROM OutboxMessages WHERE SentAt IS NULL') === 0,
    'previous outbox drained before fault',
  );
  await runtime.stop(service);
  const directory = path.resolve('artifacts/faults', tag, service, point);
  fs.mkdirSync(directory, { recursive: true });
  const extra = {
    Fault__Enabled: 'true',
    Fault__Point: point,
    Fault__Directory: directory,
    Outbox__LeaseSeconds: '3',
    RabbitMQ__MaxRetries: '2',
  };
  const child = runtime.start(service, extra);
  const exit = new Promise((resolve) => child.once('exit', resolve));
  await ready(service);
  await action();
  await Promise.race([
    exit,
    pause(30000).then(() => {
      throw new Error('Fault hook did not terminate ' + service);
    }),
  ]);
  assert.ok(fs.existsSync(path.join(directory, point + '.once')));
  runtime.start(service, extra);
  await ready(service);
}

async function main() {
  await until(() => sql('master', 'SELECT 1') === '1', 'SQL Server readiness', 120000);
  for (const service of ['auth', 'user', 'restaurant', 'order', 'payment'])
    runtime.start(service, {
      MOCK_CONTROL_ENABLED: 'true',
      RabbitMQ__MaxRetries: '2',
      Outbox__LeaseSeconds: '3',
    });
  await Promise.all(['auth', 'user', 'restaurant', 'order', 'payment'].map(ready));
  mongo = await mongoose
    .createConnection(
      `mongodb://127.0.0.1:${conf.MONGO_PORT || 27018}/auth_db?replicaSet=rs0&directConnection=true`,
    )
    .asPromise();
  infrastructure.mongo = (await mongo.db.admin().command({ buildInfo: 1 })).version;
  infrastructure.rabbit = compose(
    'exec',
    '-T',
    'rabbitmq',
    'rabbitmq-diagnostics',
    '-q',
    'server_version',
  ).trim();
  infrastructure.sql = sql(
    'master',
    "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(50))",
  );
  broker = await amqp.connect(
    `amqp://${conf.RABBITMQ_USER}:${conf.RABBITMQ_PASSWORD}@127.0.0.1:${conf.RABBIT_PORT || 5672}/`,
  );
  broker.on('error', () => {});
  channel = await broker.createConfirmChannel();
  const audit = await channel.assertQueue('', { exclusive: true });
  await channel.bindQueue(audit.queue, 'grabfood.events.v1', '#');
  await channel.consume(
    audit.queue,
    (m) => {
      if (m)
        observed.push({
          body: m.content.toString('utf8'),
          event: JSON.parse(m.content.toString('utf8')),
        });
    },
    { noAck: true },
  );
  let account;
  await check(
    'Nest registration -> SQL profile -> .NET event -> Nest acknowledgement; duplicate-safe',
    async () => {
      account = await register();
      token = account.accessToken;
      owner = account.id;
      await until(
        () =>
          scalar('GrabFoodUser', `SELECT COUNT(*) FROM Profiles WHERE UserId=${quote(owner)}`) ===
          1,
        'profile created',
      );
      await until(
        async () =>
          (await mongo.db.collection('users').findOne({ _id: new mongoose.Types.ObjectId(owner) }))
            ?.profileSyncedAt,
        'Auth received UserProfileCreated',
      );
      const e = (
        await until(
          () =>
            observed.find(
              (x) => x.event.eventType === 'IdentityRegistered' && x.event.aggregateId === owner,
            ),
          'raw identity event',
        )
      ).event;
      await publish(e);
      await publish({ ...e, eventId: crypto.randomUUID() });
      await pause(750);
      assert.equal(
        scalar('GrabFoodUser', `SELECT COUNT(*) FROM Profiles WHERE UserId=${quote(owner)}`),
        1,
      );
      assert.equal(
        scalar(
          'GrabFoodUser',
          `SELECT COUNT(*) FROM InboxMessages WHERE EventId=${quote(e.eventId)}`,
        ),
        1,
      );
      const duplicate = await request('auth', '/auth/register', {
        method: 'POST',
        body: { phone: account.phone, password: account.password },
      });
      assert.equal(duplicate.status, 409);
      const row = await mongo.db
        .collection('users')
        .findOne({ _id: new mongoose.Types.ObjectId(owner) });
      assert.match(row.password, /^\$2/);
      assert.notEqual(row.password, account.password);
      await mongo.db.collection('users').updateOne({ _id: row._id }, { $set: { role: 'admin' } });
      admin = (
        await request('auth', '/auth/login', {
          method: 'POST',
          body: { phone: account.phone, password: account.password },
        })
      ).body.accessToken;
    },
  );
  await check(
    'JWT RS256, issuer/audience/expiry/signature/algorithm validation and refresh rotation',
    async () => {
      assert.equal((await request('user', '/api/v1/users/me', { token })).status, 200);
      const claims = jwt.decode(token);
      const key = fs.readFileSync('.secrets/jwt-private.pem');
      for (const change of [
        { iss: 'wrong' },
        { aud: 'wrong' },
        { exp: Math.floor(Date.now() / 1000) - 60 },
        { purpose: 'qr' },
      ]) {
        const bad = jwt.sign({ ...claims, ...change }, key, { algorithm: 'RS256' });
        assert.equal((await request('user', '/api/v1/users/me', { token: bad })).status, 401);
      }
      const hs = jwt.sign({ ...claims }, 'invalid-hmac', { algorithm: 'HS256' });
      assert.equal((await request('user', '/api/v1/users/me', { token: hs })).status, 401);
      const wrong = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 }).privateKey;
      assert.equal(
        (
          await request('user', '/api/v1/users/me', {
            token: jwt.sign({ ...claims }, wrong, { algorithm: 'RS256' }),
          })
        ).status,
        401,
      );
      const rotations = await Promise.all(
        [1, 2].map(() =>
          request('auth', '/auth/refresh', {
            method: 'POST',
            body: { refreshToken: account.refreshToken },
          }),
        ),
      );
      assert.deepEqual(rotations.map((r) => r.status).sort(), [200, 401]);
      const rotated = rotations.find((r) => r.status === 200).body.refreshToken;
      await request('auth', '/auth/logout', { method: 'POST', body: { refreshToken: rotated } });
      assert.equal(
        (
          await request('auth', '/auth/refresh', {
            method: 'POST',
            body: { refreshToken: rotated },
          })
        ).status,
        401,
      );
    },
  );
  await check(
    'existing Restaurant CRUD protected by admin; authoritative price and stock',
    async () => {
      assert.equal(
        (
          await request('restaurant', '/api/Restaurants', {
            method: 'POST',
            token,
            body: { name: 'forbidden', address: 'x' },
          })
        ).status,
        403,
      );
      let r = await request('restaurant', '/api/Restaurants', {
        method: 'POST',
        token: admin,
        body: { name: 'Test ' + tag, address: 'HCM' },
      });
      assert.equal(r.status, 201, JSON.stringify(r));
      rid = r.body.id;
      r = await request('restaurant', '/api/Menus', {
        method: 'POST',
        token: admin,
        body: { restaurantId: rid, name: 'Menu ' + tag },
      });
      assert.equal(r.status, 201, JSON.stringify(r));
      const menu = r.body.id;
      r = await request('restaurant', '/api/Categories', {
        method: 'POST',
        token: admin,
        body: { restaurantId: rid, menuId: menu, name: 'Category ' + tag },
      });
      assert.equal(r.status, 201, JSON.stringify(r));
      const category = r.body.id;
      r = await request('restaurant', '/api/Dishes', {
        method: 'POST',
        token: admin,
        body: {
          restaurantId: rid,
          categoryId: category,
          name: 'Phở ' + tag,
          price: 10000,
          stockQuantity: 100,
          isAvailable: true,
        },
      });
      assert.equal(r.status, 201, JSON.stringify(r));
      did = r.body.id;
    },
  );
  let happy;
  await check(
    'successful order, request idempotency, ownership and client price ignored',
    async () => {
      const before = stock(did),
        key = crypto.randomUUID();
      const ids = await Promise.all([create(body(did, 2), key), create(body(did, 2), key)]);
      assert.equal(ids[0], ids[1]);
      happy = ids[0];
      await state(happy, 'CONFIRMED');
      assert.equal(stock(did), before - 2);
      const r = await request('order', '/api/v1/orders/' + happy, { token });
      assert.equal(r.body.amountMinor, '20000');
      assert.equal(
        (
          await request('order', '/api/v1/orders', {
            method: 'POST',
            token,
            key,
            body: body(did, 3),
          })
        ).status,
        409,
      );
      assert.equal(
        scalar(
          'GrabFoodOrder',
          `SELECT COUNT(*) FROM OutboxMessages WHERE JSON_VALUE(Body,'$.eventType')='OrderCreated' AND JSON_VALUE(Body,'$.aggregateId')=${quote(happy)}`,
        ),
        1,
      );
      assert.equal(
        scalar(
          'GrabFoodPayment',
          `SELECT COUNT(*) FROM ProviderOperations WHERE [Key]=${quote('charge:' + happy)}`,
        ),
        1,
      );
      const other = await register();
      assert.equal(
        (await request('order', '/api/v1/orders/' + happy, { token: other.accessToken })).status,
        403,
      );
      assert.equal((await request('order', '/api/v1/orders/' + happy)).status, 401);
    },
  );
  await check('signed guest QR permits dine-in cash, rejects online/delivery/history', async () => {
    assert.equal(
      (await request('auth', '/auth/guest', { method: 'POST', body: { tableId: 'T1' } })).status,
      401,
    );
    const qr = (
      await request('auth', '/auth/qr', {
        method: 'POST',
        token: admin,
        body: { restaurantId: String(rid), tableId: 'T1' },
      })
    ).body.qrToken;
    const guest = (await request('auth', '/auth/guest', { method: 'POST', body: { qrToken: qr } }))
      .body.accessToken;
    assert.ok(guest);
    assert.equal(
      (
        await request('order', '/api/v1/orders', {
          method: 'POST',
          token: guest,
          key: crypto.randomUUID(),
          body: body(),
        })
      ).status,
      403,
    );
    assert.equal((await request('order', '/api/v1/orders', { token: guest })).status, 403);
    const id = await create(
      { ...body(), fulfillment: 'DINE_IN', paymentMethod: 'CASH', tableId: 'T1' },
      crypto.randomUUID(),
      guest,
    );
    await state(id, 'CONFIRMED');
  });
  await check('Restaurant rejection completes compensation without provider charge', async () => {
    const id = await create(body('99999999'));
    await state(id, 'REJECTED');
    assert.equal(
      scalar(
        'GrabFoodPayment',
        `SELECT COUNT(*) FROM ProviderOperations WHERE [Key]=${quote('charge:' + id)}`,
      ),
      0,
    );
  });
  await check(
    'numeric ID aliases cannot reserve the same dish twice or oversell stock',
    async () => {
      const before = stock(did),
        quantity = Math.max(1, Math.floor(before * 0.75));
      const id = await create({
        ...body(),
        items: [
          { dishId: String(did), quantity },
          { dishId: '0' + did, quantity },
        ],
      });
      await state(id, 'REJECTED');
      assert.equal(stock(did), before);
    },
  );
  await check('definitive payment failure releases reservation exactly once', async () => {
    const before = stock(did);
    await withScenario('failure', async (id) => {
      await state(id, 'CANCELLED');
      assert.equal(stock(did), before);
      assert.equal(paymentState(id), 'FAILED');
    });
  });
  await check(
    'timeout remains UNKNOWN; persisted deadline cancels; reconciliation confirms refund',
    async () => {
      await withScenario('timeout', async (id) => {
        await until(() => paymentState(id) === 'UNKNOWN', 'payment unknown');
        sql(
          'GrabFoodOrder',
          `UPDATE Orders SET Deadline=DATEADD(second,-1,SYSUTCDATETIME()) WHERE Id=${quote(id)}`,
        );
        await state(id, 'CANCELLING');
        await pause(1000);
        assert.equal(orderState(id), 'CANCELLING');
        assert.equal(
          scalar(
            'GrabFoodPayment',
            `SELECT CAST(CompensationReported AS int) FROM Payments WHERE OrderId=${quote(id)}`,
          ),
          0,
        );
        sql(
          'GrabFoodPayment',
          `UPDATE ProviderOperations SET State='SUCCEEDED' WHERE [Key]=${quote('charge:' + id)}`,
        );
        await state(id, 'CANCELLED');
        assert.equal(
          scalar(
            'GrabFoodPayment',
            `SELECT COUNT(*) FROM ProviderOperations WHERE [Key]=${quote('refund:' + id)}`,
          ),
          1,
        );
      });
    },
  );
  let late;
  await check(
    'late success after cancellation is refunded; duplicate result never reconfirms',
    async () => {
      late = await withScenario('late-success', async (id) => {
        await until(() => paymentState(id) === 'UNKNOWN', 'unknown before late settlement');
        await cancel(id);
        await state(id, 'CANCELLED');
        assert.equal(
          scalar(
            'GrabFoodPayment',
            `SELECT COUNT(*) FROM ProviderOperations WHERE [Key]=${quote('refund:' + id)}`,
          ),
          1,
        );
      });
      const accepted = observed.find(
        (x) => x.event.eventType === 'RestaurantOrderAccepted' && x.event.aggregateId === late,
      ).event.payload;
      const success = envelope('PaymentSucceeded', 'payment-service', late, {
        orderId: late,
        reservationId: accepted.reservationId,
        money: accepted.money,
        paymentId: 'payment:' + late,
      });
      await publish(success);
      await publish(success);
      await pause(1000);
      await state(late, 'CANCELLED');
      assert.equal(
        scalar(
          'GrabFoodPayment',
          `SELECT COUNT(*) FROM ProviderOperations WHERE [Key]=${quote('refund:' + late)}`,
        ),
        1,
      );
      assert.equal(
        scalar(
          'GrabFoodOrder',
          `SELECT COUNT(*) FROM OutboxMessages WHERE JSON_VALUE(Body,'$.eventType')='OrderConfirmed' AND JSON_VALUE(Body,'$.aggregateId')=${quote(late)}`,
        ),
        0,
      );
    },
  );
  await check(
    'refund failure exhausts bounded retries, stays pending, explicit retry repairs',
    async () => {
      await withScenario('refund-failure', async (id) => {
        await until(
          () =>
            sql(
              'GrabFoodPayment',
              `SELECT State FROM ProviderOperations WHERE [Key]=${quote('charge:' + id)}`,
            ) === 'SUCCEEDED',
          'provider charged before response',
        );
        await cancel(id);
        await until(
          () => paymentState(id) === 'COMPENSATION_PENDING',
          'bounded refund retries',
          45000,
        );
        assert.equal(orderState(id), 'CANCELLING');
        assert.equal(
          (
            await request('payment', `/api/v1/payments/mock/scenarios/${id}`, {
              method: 'PUT',
              token: admin,
              body: { mode: 'success' },
            })
          ).status,
          200,
        );
        assert.equal(
          (
            await request('payment', `/api/v1/payments/${id}/retry-compensation`, {
              method: 'POST',
              token: admin,
            })
          ).status,
          202,
        );
        await state(id, 'CANCELLED');
      });
    },
  );
  await check('restaurant cancellation tombstone handles cancel before OrderCreated', async () => {
    const id = 'out-of-order-' + tag,
      before = stock(did);
    const cancelEvent = envelope('OrderCancellationRequested', 'order-service', id, {
      orderId: id,
      reason: 'test cancel first',
    });
    await publish(cancelEvent);
    await until(
      () =>
        sql('RestaurantDb', `SELECT State FROM OrderReservation WHERE OrderId=${quote(id)}`) ===
        'RELEASED',
      'tombstone persisted',
    );
    await publish(
      envelope('OrderCreated', 'order-service', id, {
        orderId: id,
        restaurantId: String(rid),
        items: [{ dishId: String(did), quantity: 1 }],
        fulfillment: 'DINE_IN',
        paymentMethod: 'CASH',
        deadline: new Date(Date.now() + 60000).toISOString(),
      }),
    );
    await pause(750);
    assert.equal(stock(did), before);
  });
  await check('concurrent orders cannot reserve beyond available dish stock', async () => {
    const category = scalar('RestaurantDb', `SELECT CategoryId FROM Dishes WHERE Id=${did}`);
    const r = await request('restaurant', '/api/Dishes', {
      method: 'POST',
      token: admin,
      body: {
        restaurantId: rid,
        categoryId: category,
        name: 'Limited ' + tag,
        price: 20000,
        stockQuantity: 3,
        isAvailable: true,
      },
    });
    assert.equal(r.status, 201);
    const limited = r.body.id;
    const ids = await Promise.all(Array.from({ length: 6 }, () => create(body(limited))));
    await until(
      () => ids.every((id) => ['CONFIRMED', 'REJECTED'].includes(orderState(id))),
      'concurrent Saga results',
      60000,
    );
    assert.equal(ids.filter((id) => orderState(id) === 'CONFIRMED').length, 3);
    assert.equal(stock(limited), 0);
    assert.equal(ids.filter((id) => orderState(id) === 'REJECTED').length, 3);
  });
  await check(
    'deleting a held dish preserves its row so cancellation can restore stock',
    async () => {
      const category = scalar('RestaurantDb', `SELECT CategoryId FROM Dishes WHERE Id=${did}`),
        created = await request('restaurant', '/api/Dishes', {
          method: 'POST',
          token: admin,
          body: {
            restaurantId: rid,
            categoryId: category,
            name: 'Delete-held ' + tag,
            price: 10000,
            stockQuantity: 3,
            isAvailable: true,
          },
        });
      assert.equal(created.status, 201);
      const held = created.body.id;
      await runtime.stop('payment');
      let id;
      try {
        id = await create({ ...body(held), paymentMethod: 'CASH' });
        await until(() => stock(held) === 2, 'held before logical delete');
        assert.equal(
          (await request('restaurant', `/api/Dishes/${held}`, { method: 'DELETE', token: admin }))
            .status,
          204,
        );
        await cancel(id);
      } finally {
        runtime.start('payment', {
          MOCK_CONTROL_ENABLED: 'true',
          RabbitMQ__MaxRetries: '2',
          Outbox__LeaseSeconds: '3',
        });
        await ready('payment');
      }
      await state(id, 'CANCELLED');
      assert.equal(stock(held), 3);
      assert.equal(
        scalar('RestaurantDb', `SELECT CAST(IsAvailable AS int) FROM Dishes WHERE Id=${held}`),
        0,
      );
    },
  );
  await check(
    'consumer crash after commit before ACK produces one profile and one inbox effect',
    async () => {
      let created;
      await fault('user', 'after-commit', async () => {
        created = await register();
      });
      await until(
        () =>
          scalar(
            'GrabFoodUser',
            `SELECT COUNT(*) FROM Profiles WHERE UserId=${quote(created.id)}`,
          ) === 1,
        'profile survives crash',
      );
      await until(
        async () =>
          (
            await mongo.db
              .collection('users')
              .findOne({ _id: new mongoose.Types.ObjectId(created.id) })
          )?.profileSyncedAt,
        'outbox survives crash',
      );
      assert.equal(
        scalar(
          'GrabFoodUser',
          `SELECT COUNT(*) FROM InboxMessages WHERE EventId IN (SELECT JSON_VALUE(Body,'$.causationId') FROM OutboxMessages WHERE JSON_VALUE(Body,'$.aggregateId')=${quote(created.id)})`,
        ),
        1,
      );
    },
  );
  await check(
    'outbox crash after publish before sent flag retries same eventId without duplicate effect',
    async () => {
      let created;
      await fault('user', 'after-publish', async () => {
        created = await register();
      });
      await until(
        () =>
          scalar(
            'GrabFoodUser',
            `SELECT COUNT(*) FROM OutboxMessages WHERE SentAt IS NULL AND JSON_VALUE(Body,'$.aggregateId')=${quote(created.id)}`,
          ) === 0,
        'leased outbox recovered',
      );
      await until(
        () =>
          observed.filter(
            (x) => x.event.eventType === 'UserProfileCreated' && x.event.aggregateId === created.id,
          ).length >= 2,
        'duplicate publish captured on wire',
      );
      const entries = observed.filter(
        (x) => x.event.eventType === 'UserProfileCreated' && x.event.aggregateId === created.id,
      );
      assert.equal(new Set(entries.map((x) => x.event.eventId)).size, 1);
      assert.equal(
        await mongo.db
          .collection('inbox_v1')
          .countDocuments({ _id: 'auth-service:' + entries[0].event.eventId }),
        1,
      );
    },
  );
  await check(
    'schema rejection and finite delayed retry move durable original bytes into DLQ',
    async () => {
      const malformed = envelope('PaymentFailed', 'payment-service', 'schema-' + tag, {
        orderId: 'schema-' + tag,
        reason: 'test',
      });
      malformed.eventVersion = 999;
      await publish(malformed, 'order-service');
      const retry = envelope('PaymentFailed', 'payment-service', 'missing-' + tag, {
        orderId: 'missing-' + tag,
        reason: 'test bounded retry',
      });
      await publish(retry);
      const found = new Set(),
        others = [];
      try {
        await until(
          async () => {
            const m = await channel.get('order-service.dlq', { noAck: false });
            if (m) {
              const e = JSON.parse(m.content.toString());
              if ([malformed.eventId, retry.eventId].includes(e.eventId)) {
                found.add(e.eventId);
                assert.equal(m.content.toString(), JSON.stringify(e));
                if (e.eventId === retry.eventId)
                  assert.equal(m.properties.headers['retry-count'], 3);
                channel.ack(m);
              } else others.push(m);
            }
            return found.size === 2;
          },
          'DLQ handoff with retry-count',
          45000,
        );
      } finally {
        for (const message of others) channel.nack(message, false, true);
      }
    },
  );
  await check(
    'Mongo profile export/import rerun preserves ID mapping and verifies fields in SQL',
    async () => {
      const source = mongo.useDb('user_db');
      const legacyId = new mongoose.Types.ObjectId(),
        userId = new mongoose.Types.ObjectId().toHexString();
      await source
        .collection('userprofiles')
        .insertOne({ _id: legacyId, userId, fullName: 'Hồ sơ ' + tag, address: 'HCM', avatar: '' });
      const file = path.resolve('artifacts', `profiles-${tag}.jsonl`);
      const exporter = spawnSync(process.execPath, ['scripts/export-profiles.cjs', file], {
        encoding: 'utf8',
        env: {
          ...process.env,
          SOURCE_MONGO_URI: `mongodb://127.0.0.1:${conf.MONGO_PORT || 27018}/user_db?directConnection=true`,
        },
      });
      assert.equal(exporter.status, 0, exporter.stderr);
      const env = {
        ...process.env,
        DB_CONNECTION_STRING: `Server=127.0.0.1,${conf.SQL_PORT || 14333};Database=GrabFoodUser;User Id=sa;Password=${conf.MSSQL_SA_PASSWORD};TrustServerCertificate=True;Encrypt=True`,
      };
      for (const extra of [[], [], ['--verify']]) {
        const r = spawnSync(
          'dotnet',
          ['tools/ProfileImport/bin/Debug/net10.0/ProfileImport.dll', file, ...extra],
          { encoding: 'utf8', env },
        );
        assert.equal(r.status, 0, r.stderr);
      }
      assert.equal(
        scalar(
          'GrabFoodUser',
          `SELECT COUNT(*) FROM Profiles WHERE UserId=${quote(userId)} AND LegacyId=${quote(String(legacyId))}`,
        ),
        1,
      );
    },
  );
  await check(
    'Auth account migration and identity backfill rerun preserve bcrypt/ObjectId and event IDs',
    async () => {
      const file = path.resolve('artifacts', `identities-${tag}.jsonl`),
        base = `mongodb://127.0.0.1:${conf.MONGO_PORT || 27018}/`,
        targetName = 'auth_migration_' + tag;
      const run = (script, args, uri) => {
        const p = spawnSync(process.execPath, [script, ...args], {
          encoding: 'utf8',
          env: { ...process.env, MONGO_URI: uri },
        });
        assert.equal(p.status, 0, p.stderr);
      };
      run('scripts/migrate-auth.cjs', ['export', file], base + 'auth_db?directConnection=true');
      const targetUri = base + targetName + '?replicaSet=rs0&directConnection=true';
      for (const mode of ['import', 'import', 'verify'])
        run('scripts/migrate-auth.cjs', [mode, file], targetUri);
      run('scripts/backfill-identities.cjs', [], targetUri);
      const target = mongo.useDb(targetName),
        first = await target.collection('outbox_v1').find().toArray();
      run('scripts/backfill-identities.cjs', [], targetUri);
      const second = await target.collection('outbox_v1').find().toArray();
      assert.deepEqual(second, first);
      const original = await mongo.db
          .collection('users')
          .findOne({ _id: new mongoose.Types.ObjectId(owner) }),
        copy = await target.collection('users').findOne({ _id: original._id });
      assert.equal(copy.password, original.password);
      assert.equal(copy.phone, original.phone);
    },
  );
  // Broker interruption closes audit connection; all durable subscriber queues remain.
  await channel.close();
  await broker.close();
  channel = null;
  broker = null;
  await check(
    'broker stop/recovery drains Mongo and SQL outboxes and restores consumers',
    async () => {
      compose('stop', 'rabbitmq');
      let id, registered;
      try {
        registered = await register();
        id = await create();
        assert.equal(orderState(id), 'PENDING');
        assert.ok(
          await mongo.db
            .collection('outbox_v1')
            .countDocuments({ sentAt: null, 'body.aggregateId': registered.id }),
        );
        const pending = await request('user', '/api/v1/users/me', {
          token: registered.accessToken,
        });
        assert.equal(pending.status, 202);
        assert.equal(pending.body.code, 'PROFILE_PENDING');
        assert.equal(
          (
            await request('user', '/api/v1/users/me', {
              method: 'PUT',
              token: registered.accessToken,
              body: { fullName: 'pending' },
            })
          ).status,
          202,
        );
      } finally {
        compose('start', 'rabbitmq');
      }
      await state(id, 'CONFIRMED', 120000);
      await until(
        () =>
          scalar(
            'GrabFoodUser',
            `SELECT COUNT(*) FROM Profiles WHERE UserId=${quote(registered.id)}`,
          ) === 1,
        'profile after broker recovery',
        120000,
      );
      await Promise.all(['auth', 'user', 'restaurant', 'order', 'payment'].map(ready));
    },
  );
  await check(
    'captured RabbitMQ wire messages follow shared schema, UTF-8 and contain no secrets',
    async () => {
      assert.ok(observed.some((x) => x.event.eventType === 'IdentityRegistered'));
      assert.ok(observed.some((x) => x.event.eventType === 'UserProfileCreated'));
      for (const message of observed) {
        parseEvent(Buffer.from(message.body, 'utf8'));
        assert.doesNotMatch(message.body, /password|refreshToken|accessToken/i);
        assert.equal(message.event.message, undefined);
      }
    },
  );
}
main()
  .catch((error) => {
    console.error(error.stack);
    process.exitCode = 1;
  })
  .finally(async () => {
    fs.mkdirSync('artifacts', { recursive: true });
    fs.writeFileSync(
      'artifacts/integration-results.json',
      JSON.stringify(
        { runId: tag, at: new Date().toISOString(), infrastructure, checks: results },
        null,
        2,
      ),
    );
    await channel?.close().catch(() => {});
    await broker?.close().catch(() => {});
    await mongo?.close().catch(() => {});
    await runtime.stopAll();
    console.log(
      `${results.filter((x) => x.status === 'PASS').length}/${results.length} integration groups passed; artifacts/integration-results.json`,
    );
  });
