import { Body, Controller, Get, Headers, HttpCode, Post, Res } from '@nestjs/common';
import type { Response } from 'express';
import { AuthService } from '../application/auth.service';
import { MongoStore } from '../infrastructure/mongo-store';
import { RabbitWorker } from '../infrastructure/rabbit-worker';

@Controller()
export class AuthController {
  constructor(
    private readonly auth: AuthService,
    private readonly store: MongoStore,
    private readonly worker: RabbitWorker,
  ) {}

  @Post('auth/register')
  register(@Body() body: Record<string, unknown>) {
    return this.auth.register(body || {});
  }

  @HttpCode(200)
  @Post('auth/login')
  login(@Body() body: Record<string, unknown>) {
    return this.auth.login(body || {});
  }

  @HttpCode(200)
  @Post('auth/refresh')
  refresh(@Body() body: Record<string, unknown>) {
    return this.auth.refresh(body?.refreshToken);
  }

  @HttpCode(200)
  @Post('auth/logout')
  logout(@Body() body: Record<string, unknown>) {
    return this.auth.logout(body?.refreshToken);
  }

  @HttpCode(200)
  @Post('auth/guest')
  guest(@Body() body: Record<string, unknown>) {
    return this.auth.guest(body || {});
  }

  @Post('auth/qr')
  qr(
    @Headers('authorization') header: string,
    @Body() body: Record<string, unknown>,
  ) {
    return this.auth.qr((header || '').replace(/^Bearer /, ''), body || {});
  }

  @Get('health/live')
  live() {
    return { status: 'alive' };
  }

  @Get('health/ready')
  async ready(@Res() response: Response) {
    try {
      const hello = await this.store.connection.db!.admin().command({ hello: 1 });
      response
        .status(this.worker.connected && hello.setName ? 200 : 503)
        .json({ ready: this.worker.connected && !!hello.setName });
    } catch {
      response.status(503).json({ ready: false });
    }
  }
}
