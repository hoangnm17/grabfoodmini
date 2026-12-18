import Ajv from 'ajv';
import addFormats from 'ajv-formats';
import { readFileSync, existsSync } from 'node:fs';
import { resolve } from 'node:path';
import { IntegrationEvent } from '../../../../contracts/typescript/events';
export const contractsDir =
  process.env.CONTRACTS_DIR ||
  (existsSync('contracts/event.schema.json') ? resolve('contracts') : resolve('../../contracts'));
const ajv = new Ajv({ strict: false });
addFormats(ajv);
const validate = ajv.compile<IntegrationEvent>(
  JSON.parse(readFileSync(resolve(contractsDir, 'event.schema.json'), 'utf8')),
);

export function parseEvent(body: Buffer): IntegrationEvent {
  const value = JSON.parse(body.toString('utf8'));
  if (!validate(value)) throw new Error('Invalid contract: ' + ajv.errorsText(validate.errors));
  const id = 'orderId' in value.payload ? value.payload.orderId : value.payload.identityId;
  if (id !== value.aggregateId || (value.sagaId !== null && value.sagaId !== id))
    throw new Error('Aggregate/saga mismatch');
  return value;
}
