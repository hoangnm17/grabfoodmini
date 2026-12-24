const fs = require('node:fs');
const path = require('node:path');
const { spawn } = require('node:child_process');
const dotenv = require('dotenv');
const root = path.resolve(__dirname, '..');

function configuration() {
  return { ...dotenv.parse(fs.readFileSync(path.join(root, '.env.local'))), ...process.env };
}

function createRuntime() {
  const conf = configuration();
  const children = new Map();
  const artifacts = path.join(root, 'artifacts');
  fs.mkdirSync(artifacts, { recursive: true });
  const databases = {
    user: 'GrabFoodUser',
    restaurant: 'RestaurantDb',
    order: 'GrabFoodOrder',
    payment: 'GrabFoodPayment',
  };
  function start(service, extra = {}) {
    if (children.has(service)) throw new Error('Already running ' + service);
    const env = {
      ...process.env,
      ...conf,
      PORT: conf.AUTH_PORT || '3107',
      ASPNETCORE_URLS:
        'http://127.0.0.1:' +
        (conf[service.toUpperCase() + '_PORT'] ||
          { user: 3003, restaurant: 3001, order: 3002, payment: 3004 }[service]),
      AUTO_MIGRATE: 'true',
      JWT_PRIVATE_KEY_FILE: path.join(root, '.secrets/jwt-private.pem'),
      JWT_PUBLIC_KEY_FILE: path.join(root, '.secrets/jwt-public.pem'),
      MONGO_URI: `mongodb://127.0.0.1:${conf.MONGO_PORT || 27018}/auth_db?replicaSet=rs0&directConnection=true`,
      RABBITMQ_URI: `amqp://${conf.RABBITMQ_USER}:${conf.RABBITMQ_PASSWORD}@127.0.0.1:${conf.RABBIT_PORT || 5672}/`,
      RabbitMQ__Uri: `amqp://${conf.RABBITMQ_USER}:${conf.RABBITMQ_PASSWORD}@127.0.0.1:${conf.RABBIT_PORT || 5672}/`,
      DB_CONNECTION_STRING: `Server=127.0.0.1,${conf.SQL_PORT || 14333};Database=${databases[service]};User Id=sa;Password=${conf.MSSQL_SA_PASSWORD};TrustServerCertificate=True;Encrypt=True`,
      'Logging__LogLevel__Microsoft.EntityFrameworkCore': 'Warning',
      ...extra,
    };
    const log = fs.openSync(path.join(artifacts, service + '.log'), 'a');
    const child =
      service === 'auth'
        ? spawn(
            process.execPath,
            ['services/auth-service/dist/services/auth-service/src/main.js'],
            { cwd: root, env, stdio: ['ignore', log, log], windowsHide: true },
          )
        : spawn(
            'dotnet',
            [
              path.join(
                root,
                `services/${service}-service/bin/Debug/net10.0/${service}-service.dll`,
              ),
            ],
            { cwd: root, env, stdio: ['ignore', log, log], windowsHide: true },
          );
    fs.closeSync(log);
    children.set(service, child);
    child.once('exit', () => {
      if (children.get(service) === child) children.delete(service);
    });
    return child;
  }
  async function stop(service) {
    const child = children.get(service);
    if (!child) return;
    const exited = new Promise((resolve) => child.once('exit', resolve));
    child.kill();
    await exited;
  }
  async function stopAll() {
    await Promise.all([...children.keys()].map(stop));
  }
  return { start, stop, stopAll, children, conf };
}

module.exports = { createRuntime, configuration };
if (require.main === module) {
  const runtime = createRuntime();
  for (const service of ['auth', 'user', 'restaurant', 'order', 'payment']) runtime.start(service);
  console.log('Local services launched; logs in artifacts/. Ctrl+C stops these processes.');
  const shutdown = () => runtime.stopAll().then(() => process.exit());
  process.on('SIGINT', shutdown);
  process.on('SIGTERM', shutdown);
}
