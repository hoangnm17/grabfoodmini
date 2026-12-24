const { spawnSync } = require('node:child_process');
const { configuration } = require('../scripts/local-runtime.cjs');
const conf = configuration();
const composeArgs = [
  'compose',
  '--env-file',
  '.env.local',
  '-p',
  process.env.TEST_COMPOSE_PROJECT || 'grabfood-saga-test',
];

function compose(...args) {
  const r = spawnSync('docker', [...composeArgs, ...args], {
    encoding: 'utf8',
    windowsHide: true,
    maxBuffer: 5e6,
  });
  if (r.status !== 0) throw new Error('Compose failed: ' + r.stderr);
  return r.stdout;
}

function sql(database, query) {
  if (
    !['master', 'GrabFoodUser', 'RestaurantDb', 'GrabFoodOrder', 'GrabFoodPayment'].includes(
      database,
    )
  )
    throw new Error('Unexpected database');
  const r = spawnSync(
    'docker',
    [
      ...composeArgs,
      'exec',
      '-T',
      'mssql',
      'sh',
      '-c',
      'exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -h -1 -w 65535 -d "$1" -i /dev/stdin',
      'sh',
      database,
    ],
    { encoding: 'utf8', input: 'SET NOCOUNT ON;\n' + query, windowsHide: true, maxBuffer: 10e6 },
  );
  if (r.status !== 0) throw new Error('SQL query failed: ' + r.stdout + r.stderr);
  return r.stdout.trim();
}
const pause = (ms) => new Promise((r) => setTimeout(r, ms));

async function until(fn, description, timeout = 45000) {
  const end = Date.now() + timeout;
  let last;
  while (Date.now() < end) {
    try {
      const value = await fn();
      if (value) return value;
    } catch (e) {
      last = e;
    }
    await pause(250);
  }
  throw new Error('Timed out: ' + description + (last ? ' (' + last.message + ')' : ''));
}
const ports = {
  auth: conf.AUTH_PORT || 3107,
  user: conf.USER_PORT || 3003,
  restaurant: conf.RESTAURANT_PORT || 3001,
  order: conf.ORDER_PORT || 3002,
  payment: conf.PAYMENT_PORT || 3004,
};

async function request(service, path, { method = 'GET', body, token, key } = {}) {
  const headers = { 'Content-Type': 'application/json' };
  if (token) headers.Authorization = 'Bearer ' + token;
  if (key) headers['Idempotency-Key'] = key;
  const response = await fetch(`http://127.0.0.1:${ports[service]}${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
    signal: AbortSignal.timeout(10000),
  });
  const raw = await response.text();
  let data;
  try {
    data = JSON.parse(raw);
  } catch {
    data = raw;
  }
  return { status: response.status, body: data };
}

async function ready(service) {
  return until(
    async () => (await request(service, '/health/ready')).status === 200,
    service + ' readiness',
    120000,
  );
}

module.exports = { conf, compose, sql, pause, until, request, ready };
