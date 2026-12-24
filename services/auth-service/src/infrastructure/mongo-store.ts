import { ConflictException, Injectable, OnModuleDestroy } from '@nestjs/common';
import mongoose, { Connection, Schema } from 'mongoose';
import { randomUUID } from 'node:crypto';
import { Identity } from '../domain/identity';
import { IdentityStore } from '../application/identity-store';
import { IntegrationEvent } from '../../../../contracts/typescript/events';

@Injectable()
export class MongoStore extends IdentityStore implements OnModuleDestroy {
  readonly connection: Connection;
  readonly users;
  readonly refresh;
  readonly outbox;
  readonly inbox;

  constructor() {
    super();
    this.connection = mongoose.createConnection(process.env.MONGO_URI!);
    this.users = this.connection.model(
      'Identity',
      new Schema(
        {
          phone: { type: String, unique: true, required: true },
          password: String,
          username: String,
          email: String,
          role: String,
          profileSyncedAt: Date,
        },
        { timestamps: true, collection: 'users' },
      ),
    );
    this.refresh = this.connection.model(
      'Session',
      new Schema(
        {
          userId: { type: String, required: true },
          token: { type: String, unique: true },
          expiresAt: { type: Date, index: { expires: 0 } },
        },
        { collection: 'sessions_v2' },
      ),
    );
    this.outbox = this.connection.model(
      'Outbox',
      new Schema(
        {
          _id: String,
          body: Schema.Types.Mixed,
          sentAt: Date,
          leaseOwner: String,
          leaseUntil: Date,
          attempts: { type: Number, default: 0 },
          createdAt: Date,
        },
        { collection: 'outbox_v1' },
      ),
    );
    this.inbox = this.connection.model(
      'Inbox',
      new Schema({ _id: String, processedAt: Date }, { collection: 'inbox_v1' }),
    );
    this.outbox.schema.index({ sentAt: 1, leaseUntil: 1, createdAt: 1 });
  }

  async ready() {
    await this.connection.asPromise();
    await Promise.all([
      this.users.init(),
      this.refresh.init(),
      this.outbox.init(),
      this.inbox.init(),
    ]);
  }

  private identity(doc: any): Identity {
    return {
      id: String(doc._id),
      phone: doc.phone,
      password: doc.password,
      username: doc.username || '',
      role: doc.role === 'admin' ? 'admin' : 'customer',
      email: doc.email || null,
    };
  }

  async register(value: Omit<Identity, 'id'>): Promise<Identity> {
    try {
      return await this.connection.transaction(async (session) => {
        const [doc] = await this.users.create([value], { session });
        const id = String(doc._id);
        const e: IntegrationEvent<'IdentityRegistered'> = {
          eventId: randomUUID(),
          eventType: 'IdentityRegistered',
          eventVersion: 1,
          occurredAt: new Date().toISOString(),
          producer: 'auth-service',
          correlationId: randomUUID(),
          causationId: null,
          sagaId: null,
          aggregateId: id,
          payload: { identityId: id, phone: value.phone, displayName: value.username },
        };
        await this.outbox.create([{ _id: e.eventId, body: e, createdAt: new Date() }], { session });
        return this.identity(doc);
      });
    } catch (error) {
      if ((error as any).code === 11000) throw new ConflictException('Phone already registered');
      throw error;
    }
  }

  async findPhone(phone: string) {
    const doc = await this.users.findOne({ phone }).lean();
    return doc ? this.identity(doc) : null;
  }

  async addRefresh(identity: Identity, token: string, expiresAt: Date) {
    await this.refresh.create({ userId: identity.id, token, expiresAt });
  }

  async rotateRefresh(oldHash: string, newHash: string, expiresAt: Date) {
    return this.connection.transaction(async (session) => {
      const old = await this.refresh.findOneAndDelete(
        { token: oldHash, expiresAt: { $gt: new Date() } },
        { session },
      );
      if (!old) return null;
      const doc = await this.users.findById(old.userId).session(session);
      if (!doc) return null;
      await this.refresh.create([{ userId: old.userId, token: newHash, expiresAt }], { session });
      return this.identity(doc);
    });
  }

  async revoke(token: string) {
    await this.refresh.deleteOne({ token });
  }

  async profileCreated(e: IntegrationEvent<'UserProfileCreated'>) {
    await this.connection.transaction(async (session) => {
      const key = 'auth-service:' + e.eventId;
      if (await this.inbox.exists({ _id: key }).session(session)) return;
      await this.users.updateOne(
        { _id: e.payload.identityId },
        { $set: { profileSyncedAt: new Date() } },
        { session },
      );
      await this.inbox.create([{ _id: key, processedAt: new Date() }], { session });
    });
  }

  async onModuleDestroy() {
    await this.connection.close();
  }
}
