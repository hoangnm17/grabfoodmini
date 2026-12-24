const { generateKeyPairSync } = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const dir = path.resolve(__dirname, '../.secrets');
fs.mkdirSync(dir, { recursive: true });
if (
  fs.existsSync(path.join(dir, 'jwt-private.pem')) ||
  fs.existsSync(path.join(dir, 'jwt-public.pem'))
)
  throw new Error('Keys already exist; refusing implicit rotation');
const keys = generateKeyPairSync('rsa', {
  modulusLength: 3072,
  publicKeyEncoding: { type: 'spki', format: 'pem' },
  privateKeyEncoding: { type: 'pkcs8', format: 'pem' },
});
fs.writeFileSync(path.join(dir, 'jwt-private.pem'), keys.privateKey, { mode: 0o600 });
fs.writeFileSync(path.join(dir, 'jwt-public.pem'), keys.publicKey);
console.log('Created .secrets PEM keys; never commit private keys.');
