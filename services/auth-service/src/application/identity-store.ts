import { Identity } from '../domain/identity';

export abstract class IdentityStore {
  abstract register(value: Omit<Identity, 'id'>): Promise<Identity>;
  abstract findPhone(phone: string): Promise<Identity | null>;
  abstract addRefresh(identity: Identity, hash: string, expiresAt: Date): Promise<void>;
  abstract rotateRefresh(
    oldHash: string,
    newHash: string,
    expiresAt: Date,
  ): Promise<Identity | null>;
  abstract revoke(hash: string): Promise<void>;
}
