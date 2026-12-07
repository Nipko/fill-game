// Herramienta de datos del servidor propio (server/ddb-dump.ts y server/ddb-copy.ts): la que mueve la base de prod.
import { existsSync, mkdtempSync, readdirSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import * as path from 'node:path';
import {
  BatchWriteItemCommand,
  ConditionalCheckFailedException,
  DeleteItemCommand,
  DescribeTableCommand,
  DynamoDBClient,
  PutItemCommand,
  ScanCommand,
} from '@aws-sdk/client-dynamodb';
import type { AttributeValue } from '@aws-sdk/client-dynamodb';
import { DeleteCommand, DynamoDBDocumentClient, ScanCommand as DocScanCommand } from '@aws-sdk/lib-dynamodb';
import { mockClient } from 'aws-sdk-client-mock';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { loadConfig } from '../../lib/config.ts';
import { run } from '../../server/ddb-copy.ts';
import { applyChanges, diffDumps, keyOf, load, readDump, scanAll, writeDump } from '../../server/ddb-dump.ts';
import type { DumpLine } from '../../server/ddb-dump.ts';
import { SERVER_THROTTLE } from '../../server/limits.ts';
import { sweepExpired } from '../../server/maintenance.ts';
import { PROD } from '../helpers.ts';

type Item = Record<string, AttributeValue>;
const S = (s: string): AttributeValue => ({ S: s });
const N = (n: number): AttributeValue => ({ N: String(n) });
const newClient = () => new DynamoDBClient({ region: 'sa-east-1', credentials: { accessKeyId: 't', secretAccessKey: 't' } });
async function* from(lines: DumpLine[]): AsyncGenerator<DumpLine> {
  for (const l of lines) yield await Promise.resolve(l);
}
async function collect<T>(g: AsyncIterable<T>): Promise<T[]> {
  const out: T[] = [];
  for await (const x of g) out.push(x);
  return out;
}

const mock = mockClient(DynamoDBClient);
let dir = '';
beforeEach(() => {
  mock.reset();
  dir = mkdtempSync(path.join(tmpdir(), 'af-ddb-'));
});
afterEach(() => rmSync(dir, { recursive: true, force: true }));

describe('scanAll', () => {
  it('pagina con LastEvaluatedKey y respeta el filtro de tablas', async () => {
    mock.on(ScanCommand, { TableName: 'af-prod-purchases' }).callsFake((i: { ExclusiveStartKey?: Item }) =>
      Promise.resolve(
        i.ExclusiveStartKey
          ? { Items: [{ token_hash: S('b') }] }
          : { Items: [{ token_hash: S('a') }], LastEvaluatedKey: { token_hash: S('a') } },
      ),
    );
    mock.on(ScanCommand, { TableName: 'af-prod-jobs' }).resolves({ Items: [{ job: S('voided') }] });
    const lines = await collect(scanAll(newClient(), 'af-prod', ['purchases', 'jobs']));
    expect(lines.map((l) => `${l.table}:${l.item.token_hash?.S ?? l.item.job?.S}`)).toEqual(['purchases:a', 'purchases:b', 'jobs:voided']);
    expect(mock.commandCalls(ScanCommand)).toHaveLength(3);
    expect(mock.commandCalls(ScanCommand).every((c) => c.args[0].input.ConsistentRead === true)).toBe(true);
  });

  it('para con un atributo binario en lugar de perderlo', async () => {
    mock.on(ScanCommand).resolves({ Items: [{ token_hash: S('a'), blob: { M: { x: { B: new Uint8Array([1]) } } } }] });
    await expect(collect(scanAll(newClient(), 'af-prod', ['purchases']))).rejects.toThrow(/binario/);
  });
});

describe('volcado en archivo', () => {
  it('ida y vuelta sin pérdidas (tipos, mapas, listas y números grandes)', async () => {
    const lines: DumpLine[] = [
      { table: 'purchases', item: { token_hash: S('t1'), uid: S('u'), ts: N(1733500000000), state: S('ok'), shadow_keys: { L: [S('t1#prev#1')] } } },
      { table: 'league_histogram', item: { scope: S('global#2026-W49'), bucket: N(12), count: { N: '9007199254740993' }, flags: { M: { a: { BOOL: true }, n: { NULL: true } } } } },
    ];
    const file = path.join(dir, 'd.jsonl.gz');
    expect(await writeDump(from(lines), file)).toEqual({ purchases: 1, league_histogram: 1 });
    expect(await collect(readDump(file))).toEqual(lines);
  });

  it('un volcado que falla a medias no deja archivo (ni el temporal)', async () => {
    async function* broken(): AsyncGenerator<DumpLine> {
      yield { table: 'jobs', item: { job: S('voided') } };
      await Promise.resolve();
      throw new Error('red caída');
    }
    const file = path.join(dir, 'd.jsonl.gz');
    await expect(writeDump(broken(), file)).rejects.toThrow('red caída');
    expect(readdirSync(dir)).toEqual([]);
    expect(existsSync(file)).toBe(false);
  });
});

describe('load', () => {
  const rows = (n: number): DumpLine[] => Array.from({ length: n }, (_, i) => ({ table: 'rewards', item: { nonce: S(`n${i}`) } }));

  it('lotes de 25 y reintento de UnprocessedItems con espera', async () => {
    let first = true;
    mock.on(BatchWriteItemCommand).callsFake((i: { RequestItems: Record<string, Array<{ PutRequest: { Item: Item } }>> }) => {
      const reqs = i.RequestItems['af-prod-rewards'];
      if (first) {
        first = false;
        return Promise.resolve({ UnprocessedItems: { 'af-prod-rewards': reqs.slice(0, 3) } });
      }
      return Promise.resolve({});
    });
    const waits: number[] = [];
    const written = await load(newClient(), 'af-prod', from(rows(30)), { sleep: (ms) => { waits.push(ms); return Promise.resolve(); } });
    expect(written).toEqual({ rewards: 30 });
    const sizes = mock.commandCalls(BatchWriteItemCommand).map((c) => c.args[0].input.RequestItems!['af-prod-rewards'].length);
    expect(sizes).toEqual([25, 3, 5]);
    expect(waits).toEqual([100]);
  });

  it('se rinde a los 8 intentos', async () => {
    mock.on(BatchWriteItemCommand).callsFake((i: { RequestItems: Record<string, unknown[]> }) =>
      Promise.resolve({ UnprocessedItems: i.RequestItems }),
    );
    await expect(load(newClient(), 'af-prod', from(rows(2)), { sleep: () => Promise.resolve() })).rejects.toThrow(/No se pudieron escribir 2 filas/);
    expect(mock.commandCalls(BatchWriteItemCommand)).toHaveLength(8);
  });

  it('--only-missing: salta las que ya existen y relanza cualquier otro error', async () => {
    mock
      .on(PutItemCommand)
      .rejectsOnce(new ConditionalCheckFailedException({ message: 'existe', $metadata: {} }))
      .resolves({});
    const written = await load(newClient(), 'af-prod', from(rows(2)), { onlyMissing: true });
    expect(written).toEqual({ rewards: 1 });
    const put = mock.commandCalls(PutItemCommand)[0].args[0].input;
    expect(put.ConditionExpression).toBe('attribute_not_exists(#pk)');
    expect(put.ExpressionAttributeNames).toEqual({ '#pk': 'nonce' });

    mock.reset();
    mock.on(PutItemCommand).rejects(Object.assign(new Error('caída'), { name: 'InternalServerError' }));
    await expect(load(newClient(), 'af-prod', from(rows(1)), { onlyMissing: true })).rejects.toThrow('caída');
  });

  it('rechaza tablas desconocidas', async () => {
    await expect(load(newClient(), 'af-prod', from([{ table: 'otra', item: {} }]))).rejects.toThrow(/desconocida/);
  });
});

describe('delta entre dos volcados', () => {
  it('trae filas nuevas, modificadas y borradas; ignora el orden de los atributos', async () => {
    const base: DumpLine[] = [
      { table: 'purchases', item: { token_hash: S('igual'), state: S('ok'), uid: S('u1') } },
      { table: 'purchases', item: { token_hash: S('cambia'), state: S('ok') } },
      { table: 'league_players', item: { uid: S('u2'), week: S('2026-W49'), points: N(10) } },
      { table: 'account_codes', item: { code_hash: S('borrada'), uid: S('u3') } },
    ];
    const next: DumpLine[] = [
      { table: 'purchases', item: { uid: S('u1'), state: S('ok'), token_hash: S('igual') } },
      { table: 'purchases', item: { token_hash: S('cambia'), state: S('voided') } },
      { table: 'league_players', item: { uid: S('u2'), week: S('2026-W49'), points: N(15) } },
      { table: 'league_players', item: { uid: S('u2'), week: S('2026-W50'), points: N(1) } },
    ];
    const changes = await collect(diffDumps(from(base), from(next)));
    expect(changes.map((c) => `${c.op} ${c.table} ${keyOf(c.table, c.item)}`).sort()).toEqual(
      [
        `put purchases ${keyOf('purchases', { token_hash: S('cambia') })}`,
        `put league_players ${keyOf('league_players', { uid: S('u2'), week: S('2026-W49') })}`,
        `put league_players ${keyOf('league_players', { uid: S('u2'), week: S('2026-W50') })}`,
        `delete account_codes ${keyOf('account_codes', { code_hash: S('borrada') })}`,
      ].sort(),
    );
    const del = changes.find((c) => c.op === 'delete')!;
    expect(del.item).toEqual({ code_hash: S('borrada') });
  });

  it('applyChanges escribe y borra por la clave completa', async () => {
    mock.on(PutItemCommand).resolves({});
    mock.on(DeleteItemCommand).resolves({});
    async function* changes() {
      yield await Promise.resolve({ table: 'league_board', op: 'delete' as const, item: { scope: S('global'), sort: S('x'), extra: S('y') } });
      yield { table: 'rewards', op: 'put' as const, item: { nonce: S('n1'), uid: S('u') } };
    }
    const out = await applyChanges(newClient(), 'af-prod', changes());
    expect(out).toEqual({ league_board: { put: 0, delete: 1 }, rewards: { put: 1, delete: 0 } });
    expect(mock.commandCalls(DeleteItemCommand)[0].args[0].input).toEqual({ TableName: 'af-prod-league_board', Key: { scope: S('global'), sort: S('x') } });
    expect(mock.commandCalls(PutItemCommand)[0].args[0].input.TableName).toBe('af-prod-rewards');
  });
});

describe('ddb-copy (línea de órdenes)', () => {
  const quiet = { out: () => undefined, err: () => undefined };
  const call = (argv: string[]) => run(argv, () => newClient(), quiet.out, quiet.err);

  it('argumentos: código 2', async () => {
    expect(await call([])).toBe(2);
    expect(await call(['dump', '--prefix', 'af-staging', '--out', 'x'])).toBe(2);
    expect(await call(['dump', '--prefix', 'af-prod'])).toBe(2);
    expect(await call(['dump', '--prefix', 'af-prod', '--out', 'x', '--tables', 'purchases,otra'])).toBe(2);
    expect(await call(['load', 'suelto', '--prefix', 'af-prod'])).toBe(2);
    expect(await call(['delta', '--prefix', 'af-prod', '--base', 'a'])).toBe(2);
    // copy: exactamente un lado es DynamoDB Local.
    expect(await call(['copy', '--prefix', 'af-prod'])).toBe(2);
    expect(await call(['copy', '--prefix', 'af-prod', '--to-endpoint', 'http://a', '--from-endpoint', 'http://b'])).toBe(2);
  });

  it('dump → load en DynamoDB Local crea las tablas que falten', async () => {
    mock.on(ScanCommand).resolves({ Items: [] });
    mock.on(ScanCommand, { TableName: 'af-prod-jobs' }).resolves({ Items: [{ job: S('voided'), cursor_ms: N(1) }] });
    const file = path.join(dir, 'p.jsonl.gz');
    expect(await call(['dump', '--prefix', 'af-prod', '--out', file])).toBe(0);
    mock.on(DescribeTableCommand).resolves({});
    mock.on(BatchWriteItemCommand).resolves({});
    expect(await call(['load', '--prefix', 'af-prod', '--in', file, '--endpoint', 'http://dynamodb:8000'])).toBe(0);
    expect(mock.commandCalls(DescribeTableCommand)).toHaveLength(10);
    const batch = mock.commandCalls(BatchWriteItemCommand)[0].args[0].input.RequestItems!['af-prod-jobs'];
    expect(batch[0].PutRequest!.Item).toEqual({ job: S('voided'), cursor_ms: N(1) });
  });

  it('delta desde dos archivos', async () => {
    const a = path.join(dir, 'a.jsonl.gz');
    const b = path.join(dir, 'b.jsonl.gz');
    await writeDump(from([{ table: 'rewards', item: { nonce: S('n1') } }]), a);
    await writeDump(from([{ table: 'rewards', item: { nonce: S('n2') } }]), b);
    mock.on(PutItemCommand).resolves({});
    mock.on(DeleteItemCommand).resolves({});
    expect(await call(['delta', '--prefix', 'af-prod', '--base', a, '--new', b, '--endpoint', 'http://dynamodb:8000'])).toBe(0);
    expect(mock.commandCalls(PutItemCommand)[0].args[0].input.Item).toEqual({ nonce: S('n2') });
    expect(mock.commandCalls(DeleteItemCommand)[0].args[0].input.Key).toEqual({ nonce: S('n1') });
  });
});

describe('servidor: más piezas', () => {
  it('el barrido pagina', async () => {
    const m = mockClient(DynamoDBDocumentClient);
    try {
      m.on(DocScanCommand).callsFake((i: { TableName: string; ExclusiveStartKey?: unknown }) =>
        Promise.resolve(
          i.TableName !== 'af-prod-integrity'
            ? { Items: [] }
            : i.ExclusiveStartKey
              ? { Items: [{ uid: 'b' }] }
              : { Items: [{ uid: 'a' }], LastEvaluatedKey: { uid: 'a' } },
        ),
      );
      m.on(DeleteCommand).resolves({});
      const ddb = DynamoDBDocumentClient.from(newClient());
      const out = await sweepExpired(ddb, 'af-prod', Date.UTC(2026, 11, 7));
      expect(out.integrity).toBe(2);
    } finally {
      m.restore();
    }
  });

  it('los límites del servidor son los de lib/config.ts', () => {
    const cfg = loadConfig({ tryGetContext: (k: string) => (PROD as Record<string, string>)[k] });
    expect(SERVER_THROTTLE.default).toEqual(cfg.apiThrottle);
    expect(SERVER_THROTTLE.delete).toEqual(cfg.deleteThrottle);
  });
});
