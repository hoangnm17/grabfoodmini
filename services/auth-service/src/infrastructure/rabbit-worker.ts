import { Injectable, Logger, OnModuleInit, OnModuleDestroy } from '@nestjs/common';
import amqp, { ConfirmChannel, ChannelModel, ConsumeMessage, Options } from 'amqplib';
import { randomUUID } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { MongoStore } from './mongo-store';
import { contractsDir, parseEvent } from './events';
import { IntegrationEvent } from '../../../../contracts/typescript/events';

@Injectable()
export class RabbitWorker implements OnModuleInit, OnModuleDestroy {
  readonly log = new Logger('auth-service');
  connected = false;
  private stopped = false;
  private run?: Promise<void>;
  private connection?: ChannelModel;

  constructor(private readonly store: MongoStore) {}

  onModuleInit() {
    this.run = this.loop();
  }

  private async publish(
    channel: ConfirmChannel,
    exchange: string,
    key: string,
    body: Buffer,
    options: Options.Publish = {},
  ) {
    let returned = false;
    const onReturn = () => {
      returned = true;
    };
    channel.on('return', onReturn);
    try {
      await new Promise<void>((resolve, reject) =>
        channel.publish(
          exchange,
          key,
          body,
          {
            ...options,
            persistent: true,
            mandatory: true,
            contentType: 'application/json',
            contentEncoding: 'utf-8',
          },
          (error) => (error ? reject(error) : resolve()),
        ),
      );
      if (returned) throw new Error('Unroutable message');
    } finally {
      channel.off('return', onReturn);
    }
  }

  private async topology(channel: ConfirmChannel) {
    const topology = JSON.parse(readFileSync(resolve(contractsDir, 'topology.json'), 'utf8'));
    await channel.assertExchange(topology.exchange, 'topic', { durable: true });
    for (const [name, events] of Object.entries(topology.subscribers)) {
      for (const suffix of ['', '.retry', '.dlq'])
        await channel.assertQueue(name + suffix, {
          durable: true,
          arguments: { 'x-queue-type': 'quorum' },
        });
      for (const event of events as string[])
        await channel.bindQueue(name, topology.exchange, event + '.v1');
    }
  }

  private async loop() {
    let delay = 1000;
    while (!this.stopped) {
      try {
        await this.store.ready();
        const connection = await amqp.connect(process.env.RABBITMQ_URI!);
        this.connection = connection;
        let closed = false;
        connection.on('error', (e) => this.log.error(e.message));
        connection.on('close', () => {
          closed = true;
          this.connected = false;
        });
        const pub = await connection.createConfirmChannel();
        pub.on('error', (e) => this.log.error(e.message));
        await this.topology(pub);
        const consumer = await connection.createChannel();
        await consumer.prefetch(Number(process.env.RABBITMQ_PREFETCH || 8));
        const retry = await connection.createChannel();
        await retry.prefetch(1);
        const transfer = await connection.createConfirmChannel();
        for (const ch of [pub, consumer, retry, transfer]) {
          if (ch !== pub) ch.on('error', (e) => this.log.error(e.message));
          ch.on('close', () => {
            closed = true;
            this.connected = false;
          });
        }
        // Serialize transfers: mandatory return belongs to exactly one outstanding publish.
        let pending = Promise.resolve();
        const transferMessage = (
          q: string,
          m: ConsumeMessage,
          headers: Record<string, unknown>,
        ) => {
          const next = pending.then(() =>
            this.publish(transfer, '', q, m.content, {
              messageId: m.properties.messageId,
              headers,
            }),
          );
          pending = next.catch(() => {});
          return next;
        };
        await consumer.consume('auth-service', async (m) => {
          if (!m) return;
          try {
            const e = parseEvent(m.content);
            if (e.eventType !== 'UserProfileCreated')
              throw new Error('Unsupported auth subscription');
            await this.store.profileCreated(e as IntegrationEvent<'UserProfileCreated'>);
            consumer.ack(m);
          } catch (e) {
            const count = Number(m.properties.headers?.['retry-count'] || 0) + 1;
            try {
              await transferMessage(count > 4 ? 'auth-service.dlq' : 'auth-service.retry', m, {
                'retry-count': count,
                'due-at': Date.now() + Math.min(60000, 1000 * 2 ** count),
              });
              consumer.ack(m);
            } catch {
              await connection.close().catch(() => {});
            }
            this.log.warn({
              service: 'auth-service',
              eventId: m.properties.messageId,
              retryCount: count,
              error: (e as Error).message,
            });
          }
        });
        await retry.consume('auth-service.retry', async (m) => {
          if (!m) return;
          try {
            await this.pause(
              Math.max(
                0,
                Math.min(60000, Number(m.properties.headers?.['due-at'] || 0) - Date.now()),
              ),
            );
            if (this.stopped) return;
            await transferMessage('auth-service', m, m.properties.headers || {});
            retry.ack(m);
          } catch {
            await connection.close().catch(() => {});
          }
        });
        this.connected = true;
        delay = 1000;
        while (!this.stopped && !closed) {
          const owner = randomUUID();
          const entry = await this.store.outbox
            .findOneAndUpdate(
              { sentAt: null, $or: [{ leaseUntil: null }, { leaseUntil: { $lt: new Date() } }] },
              {
                $set: { leaseOwner: owner, leaseUntil: new Date(Date.now() + 60000) },
                $inc: { attempts: 1 },
              },
              { returnDocument: 'after', sort: { createdAt: 1 } },
            )
            .lean();
          if (!entry) {
            await this.pause(250);
            continue;
          }
          const body = Buffer.from(JSON.stringify(entry.body));
          const e = parseEvent(body);
          await this.publish(pub, 'grabfood.events.v1', e.eventType + '.v1', body, {
            messageId: e.eventId,
          });
          await this.store.outbox.updateOne(
            { _id: entry._id, leaseOwner: owner },
            { $set: { sentAt: new Date() }, $unset: { leaseOwner: '', leaseUntil: '' } },
          );
          this.log.log({
            service: 'auth-service',
            eventId: e.eventId,
            correlationId: e.correlationId,
            sagaId: e.sagaId,
            retryCount: (entry.attempts || 1) - 1,
          });
        }
        await connection.close().catch(() => {});
      } catch (e) {
        this.connected = false;
        this.log.error((e as Error).message);
        await this.connection?.close().catch(() => {});
      }
      await this.pause(delay);
      delay = Math.min(delay * 2, 30000);
    }
  }

  private async pause(ms: number) {
    const end = Date.now() + ms;
    while (!this.stopped && Date.now() < end)
      await new Promise((r) => setTimeout(r, Math.min(250, end - Date.now())));
  }

  async onModuleDestroy() {
    this.stopped = true;
    await this.run;
  }
}
