import { BadRequestException, Injectable, UnauthorizedException } from '@nestjs/common';
import { compare, hash } from 'bcrypt';
import { createHash, randomBytes, randomUUID } from 'node:crypto';
import { readFileSync } from 'node:fs';
import jwt, { JwtPayload } from 'jsonwebtoken';
import { IdentityStore } from './identity-store';
import { Identity, registration } from '../domain/identity';

const digest = (token: string) => createHash('sha256').update(token).digest('hex');

@Injectable()
export class AuthService {
  private readonly privateKey = readFileSync(process.env.JWT_PRIVATE_KEY_FILE!, 'utf8');
  private readonly publicKey = readFileSync(process.env.JWT_PUBLIC_KEY_FILE!, 'utf8');
  private readonly issuer = process.env.JWT_ISSUER || 'grabfood-auth';
  private readonly audience = process.env.JWT_AUDIENCE || 'grabfood-api';

  constructor(private readonly store: IdentityStore) {}

  private sign(claims: object, subject: string, expiresIn: number) {
    return jwt.sign(claims, this.privateKey, {
      algorithm: 'RS256',
      issuer: this.issuer,
      audience: this.audience,
      subject,
      expiresIn,
      jwtid: randomUUID(),
    });
  }

  verify(token: string, purpose = 'access'): JwtPayload {
    try {
      const p = jwt.verify(token, this.publicKey, {
        algorithms: ['RS256'],
        issuer: this.issuer,
        audience: this.audience,
      }) as JwtPayload;
      if (!p.sub || p.purpose !== purpose) throw new Error();
      return p;
    } catch {
      throw new UnauthorizedException('Invalid token');
    }
  }

  async register(input: Record<string, unknown>) {
    let value;
    try {
      value = registration(input);
    } catch (e) {
      throw new BadRequestException((e as Error).message);
    }
    const identity = await this.store.register({
      ...value,
      password: await hash(value.password, 12),
    });
    return {
      _id: identity.id,
      id: identity.id,
      phone: identity.phone,
      username: identity.username,
      email: identity.email,
      role: identity.role,
    };
  }

  private access(identity: Identity) {
    return this.sign(
      {
        purpose: 'access',
        role: identity.role,
        permissions: identity.role === 'admin' ? ['catalog:write'] : [],
      },
      identity.id,
      900,
    );
  }

  async login(input: Record<string, unknown>) {
    const identity =
      typeof input.phone === 'string' ? await this.store.findPhone(input.phone.trim()) : null;
    if (
      !identity ||
      typeof input.password !== 'string' ||
      !(await compare(input.password, identity.password))
    )
      throw new UnauthorizedException('Invalid credentials');
    const refreshToken = randomBytes(48).toString('base64url');
    await this.store.addRefresh(
      identity,
      digest(refreshToken),
      new Date(Date.now() + 7 * 86400000),
    );
    return { accessToken: this.access(identity), refreshToken };
  }

  async refresh(token: unknown) {
    if (typeof token !== 'string' || token.length > 1000)
      throw new UnauthorizedException('Invalid refresh token');
    const refreshToken = randomBytes(48).toString('base64url');
    const identity = await this.store.rotateRefresh(
      digest(token),
      digest(refreshToken),
      new Date(Date.now() + 7 * 86400000),
    );
    if (!identity) throw new UnauthorizedException('Invalid refresh token');
    return { accessToken: this.access(identity), refreshToken };
  }

  async logout(token: unknown) {
    if (typeof token === 'string') await this.store.revoke(digest(token));
    return { message: 'Logged out successfully' };
  }

  qr(token: string, input: Record<string, unknown>) {
    if (this.verify(token).role !== 'admin') throw new UnauthorizedException();
    if (!input.restaurantId || !input.tableId)
      throw new BadRequestException('restaurantId and tableId required');
    return {
      qrToken: this.sign(
        { purpose: 'qr', restaurantId: String(input.restaurantId), tableId: String(input.tableId) },
        randomUUID(),
        86400,
      ),
    };
  }

  guest(input: Record<string, unknown>) {
    const qr = this.verify(String(input.qrToken || ''), 'qr');
    const id = 'guest_' + randomUUID();
    const user = { id, role: 'guest', restaurantId: qr.restaurantId, tableId: qr.tableId };
    return {
      user,
      accessToken: this.sign(
        {
          purpose: 'access',
          role: 'guest',
          permissions: [],
          restaurantId: qr.restaurantId,
          tableId: qr.tableId,
        },
        id,
        4 * 3600,
      ),
    };
  }
}
