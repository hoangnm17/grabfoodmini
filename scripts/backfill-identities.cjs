const mongoose = require('mongoose');
const crypto = require('node:crypto');

(async () => {
  if (!process.env.MONGO_URI) throw new Error('MONGO_URI for target Auth replica set required');
  const connection = await mongoose.createConnection(process.env.MONGO_URI).asPromise();
  const db = connection.db;
  let count = 0;
  try {
    await db.createCollection('outbox_v1').catch((e) => {
      if (e.code !== 48) throw e;
    });
    for await (const user of db.collection('users').find()) {
      if (!user.phone || !user.password)
        throw new Error('Account lacks phone/password; manual review required: ' + user._id);
      const id = String(user._id);
      const eventId = 'identity-backfill:' + id + ':v1';
      const e = {
        eventId,
        eventType: 'IdentityRegistered',
        eventVersion: 1,
        occurredAt: new Date().toISOString(),
        producer: 'auth-service',
        correlationId: crypto.randomUUID(),
        causationId: null,
        sagaId: null,
        aggregateId: id,
        payload: { identityId: id, phone: user.phone, displayName: user.username || '' },
      };
      await connection.transaction(async (session) => {
        await db
          .collection('outbox_v1')
          .updateOne(
            { _id: eventId },
            { $setOnInsert: { body: e, createdAt: new Date(), attempts: 0 } },
            { upsert: true, session },
          );
      });
      count++;
    }
  } finally {
    await connection.close();
  }
  console.log(
    `Ensured ${count} identity outbox records; repeated runs keep event IDs and sent state.`,
  );
})().catch((e) => {
  console.error(e.message);
  process.exitCode = 1;
});
