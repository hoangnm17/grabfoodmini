// Move one durable message at a time after repairing root cause. Original eventId is preserved.
const amqp = require('amqplib');
const topology = require('../contracts/topology.json');

(async () => {
  const subscriber = process.argv[2];
  const limit = Number(process.argv[3] || '1');
  if (
    !topology.subscribers[subscriber] ||
    !Number.isInteger(limit) ||
    limit < 1 ||
    limit > 1000 ||
    !process.env.RABBITMQ_URI
  )
    throw new Error('RABBITMQ_URI, known subscriber and count 1..1000 required');
  const c = await amqp.connect(process.env.RABBITMQ_URI);
  c.on('error', () => {});
  try {
    const ch = await c.createConfirmChannel();
    let replayed = 0;
    for (; replayed < limit; replayed++) {
      const m = await ch.get(subscriber + '.dlq', { noAck: false });
      if (!m) break;
      let returned = false;
      const handler = () => {
        returned = true;
      };
      ch.on('return', handler);
      await new Promise((res, rej) =>
        ch.publish(
          '',
          subscriber,
          m.content,
          {
            persistent: true,
            mandatory: true,
            contentType: 'application/json',
            messageId: m.properties.messageId,
            headers: { 'retry-count': 0, 'replayed-at': new Date().toISOString() },
          },
          (e) => (e ? rej(e) : res()),
        ),
      );
      ch.off('return', handler);
      if (returned)
        throw new Error('Target queue unavailable; original DLQ message not acknowledged');
      ch.ack(m);
    }
    console.log(`Replayed ${replayed} messages; inbox/business keys prevent duplicate effects.`);
  } finally {
    await c.close();
  }
})().catch((e) => {
  console.error(e.message);
  process.exitCode = 1;
});
