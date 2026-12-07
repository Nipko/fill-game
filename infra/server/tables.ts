// Esquema de las 10 tablas de DynamoDB para el servidor propio (DynamoDB Local en la Mac mini). Es copia de
// lib/data-stack.ts: el test de test/server/server.test.ts compara las dos con la plantilla sintetizada, así que no se
// pueden separar sin que falle.
import { CreateTableCommand, DescribeTableCommand, ResourceNotFoundException } from '@aws-sdk/client-dynamodb';
import type { CreateTableCommandInput, DynamoDBClient } from '@aws-sdk/client-dynamodb';

export interface TableSchema {
  /** Nombre sin prefijo (`purchases`); la tabla real es `<prefijo>-<nombre>`. */
  readonly name: string;
  /** Variable de entorno que leen las funciones (`AF_TABLE_<ENV>`). */
  readonly env: string;
  readonly pk: string;
  readonly sk?: { readonly name: string; readonly type: 'S' | 'N' };
  readonly ttl: boolean;
  readonly gsi?: { readonly name: string; readonly pk: string; readonly sk?: { readonly name: string; readonly type: 'S' | 'N' } };
}

const BY_UID_TS = { name: 'by_uid', pk: 'uid', sk: { name: 'ts', type: 'N' as const } };

export const TABLES: readonly TableSchema[] = [
  { name: 'purchases', env: 'PURCHASES', pk: 'token_hash', ttl: false, gsi: BY_UID_TS },
  { name: 'rewards', env: 'REWARDS', pk: 'nonce', ttl: true, gsi: BY_UID_TS },
  { name: 'integrity', env: 'INTEGRITY', pk: 'uid', ttl: true },
  { name: 'account_codes', env: 'ACCOUNT_CODES', pk: 'code_hash', ttl: true, gsi: { name: 'by_uid', pk: 'uid' } },
  { name: 'rate_limits', env: 'RATE_LIMITS', pk: 'key', ttl: true },
  { name: 'jobs', env: 'JOBS', pk: 'job', ttl: false },
  { name: 'league_players', env: 'LEAGUE_PLAYERS', pk: 'uid', sk: { name: 'week', type: 'S' }, ttl: true },
  { name: 'league_board', env: 'LEAGUE_BOARD', pk: 'scope', sk: { name: 'sort', type: 'S' }, ttl: true },
  { name: 'league_histogram', env: 'LEAGUE_HISTOGRAM', pk: 'scope', sk: { name: 'bucket', type: 'N' }, ttl: true },
  { name: 'league_names', env: 'LEAGUE_NAMES', pk: 'uid', ttl: false },
];

/** Atributo de caducidad (segundos epoch), como TTL_ATTRIBUTE de lib/data-stack.ts. */
export const TTL_ATTRIBUTE = 'ttl';

export const tableName = (prefix: string, t: TableSchema): string => `${prefix}-${t.name}`;

/** Variables `AF_TABLE_*` de todas las tablas para un prefijo (`af-prod`). */
export function tableEnv(prefix: string): Record<string, string> {
  return Object.fromEntries(TABLES.map((t) => [`AF_TABLE_${t.env}`, tableName(prefix, t)]));
}

/** Entrada de CreateTable equivalente a la tabla del CDK (sin cifrado ni PITR, que DynamoDB Local no tiene). */
export function createTableInput(prefix: string, t: TableSchema): CreateTableCommandInput {
  const attrs = new Map<string, 'S' | 'N'>([[t.pk, 'S']]);
  if (t.sk) attrs.set(t.sk.name, t.sk.type);
  if (t.gsi) {
    attrs.set(t.gsi.pk, 'S');
    if (t.gsi.sk) attrs.set(t.gsi.sk.name, t.gsi.sk.type);
  }
  return {
    TableName: tableName(prefix, t),
    BillingMode: 'PAY_PER_REQUEST',
    AttributeDefinitions: [...attrs].map(([AttributeName, AttributeType]) => ({ AttributeName, AttributeType })),
    KeySchema: [
      { AttributeName: t.pk, KeyType: 'HASH' },
      ...(t.sk ? [{ AttributeName: t.sk.name, KeyType: 'RANGE' as const }] : []),
    ],
    ...(t.gsi
      ? {
          GlobalSecondaryIndexes: [
            {
              IndexName: t.gsi.name,
              KeySchema: [
                { AttributeName: t.gsi.pk, KeyType: 'HASH' as const },
                ...(t.gsi.sk ? [{ AttributeName: t.gsi.sk.name, KeyType: 'RANGE' as const }] : []),
              ],
              Projection: { ProjectionType: 'ALL' as const },
            },
          ],
        }
      : {}),
  };
}

/** Crea las tablas que falten (idempotente). Devuelve los nombres creados. */
export async function ensureTables(client: DynamoDBClient, prefix: string): Promise<string[]> {
  const created: string[] = [];
  for (const t of TABLES) {
    const name = tableName(prefix, t);
    try {
      await client.send(new DescribeTableCommand({ TableName: name }));
    } catch (e) {
      if (!(e instanceof ResourceNotFoundException)) throw e;
      await client.send(new CreateTableCommand(createTableInput(prefix, t)));
      created.push(name);
    }
  }
  return created;
}
