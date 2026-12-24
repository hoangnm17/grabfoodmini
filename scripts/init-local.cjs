const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const root = path.resolve(__dirname, '..');
const target = path.join(root, '.env.local');
if (!fs.existsSync(target))
  fs.writeFileSync(
    target,
    fs
      .readFileSync(path.join(root, '.env.example'), 'utf8')
      .replace('replace-with-strong-local-password', 'Gf!' + crypto.randomBytes(24).toString('hex'))
      .replace('replace-with-random-local-password', crypto.randomBytes(24).toString('hex')),
  );
if (!fs.existsSync(path.join(root, '.secrets/jwt-private.pem'))) require('./generate-keys.cjs');
console.log('Local configuration ready. Existing .env and PEM keys preserved.');
