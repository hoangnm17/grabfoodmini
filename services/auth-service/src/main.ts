import 'reflect-metadata';
import 'dotenv/config';
import { Module } from '@nestjs/common';
import { NestFactory } from '@nestjs/core';
import { AuthController } from './interfaces/auth.controller';
import { AuthService } from './application/auth.service';
import { IdentityStore } from './application/identity-store';
import { MongoStore } from './infrastructure/mongo-store';
import { RabbitWorker } from './infrastructure/rabbit-worker';

@Module({
  controllers: [AuthController],
  providers: [
    AuthService,
    MongoStore,
    { provide: IdentityStore, useExisting: MongoStore },
    RabbitWorker,
  ],
})
class AuthModule {}

async function main() {
  const app = await NestFactory.create(AuthModule);
  app.enableCors({ origin: (process.env.CORS_ORIGINS || 'http://localhost:5173').split(',') });
  app.enableShutdownHooks();
  await app.get(MongoStore).ready();
  await app.listen(Number(process.env.PORT || 3000), '0.0.0.0');
}

main().catch((error) => {
  console.error(error.message);
  process.exitCode = 1;
});
